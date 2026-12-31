// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Component } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { settle, textOf } from '../../../testing/dom.testing';
import { kcTestConfig } from '../../../testing/kc-test-config.testing';
import { kcTestTranslation, useEnglish } from '../../../testing/kc-translation.testing';
import { modelOf, providerOf, taskOf } from '../../../testing/llm-settings.testing';
import { KC_FRAME_OUTSIDE } from '../../../frame/outside/kc-frame-outside.token';
import { KcLlmSettingsSectionComponent } from './kc-llm-settings-section.component';

const SERVER_ERROR = { status: 500, statusText: 'Server Error' };

@Component({
  selector: 'kc-test-section-host',
  imports: [KcLlmSettingsSectionComponent],
  template: `<kc-llm-settings-section (loaded)="loadedCount = loadedCount + 1"><div class="app-card">App card</div></kc-llm-settings-section>`,
})
class SectionHostComponent {
  loadedCount = 0;
}

@Component({
  selector: 'kc-test-leading-card-host',
  imports: [KcLlmSettingsSectionComponent],
  template: `<kc-llm-settings-section>
    <div class="app-card">App card</div>
    @if (shown) {
      <div class="app-card" kcBeforeProviders>Leading card</div>
    }
  </kc-llm-settings-section>`,
})
class LeadingCardHostComponent {
  readonly shown = true;
}

const USAGE_URL = '/api/llm/usage/today';

describe('KcLlmSettingsSectionComponent', () => {
  let fixture: ComponentFixture<SectionHostComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;

  const open = async (): Promise<void> => {
    TestBed.configureTestingModule({
      imports: [SectionHostComponent],
      providers: [provideHttpClient(), provideHttpClientTesting(), kcTestConfig(), kcTestTranslation()],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(SectionHostComponent);
    host = fixture.nativeElement as HTMLElement;
    await settle(fixture);
  };

  const flushStart = (
    models = [modelOf({ isDefault: true })],
    providersStatus: 'ok' | 'error' = 'ok',
    tasks = [taskOf()],
  ): void => {
    const providers = http.expectOne('/api/llm/providers');
    if (providersStatus === 'ok') providers.flush([providerOf()]);
    else providers.flush(null, SERVER_ERROR);
    http.expectOne('/api/llm/models').flush(models);
    http.expectOne('/api/llm/tasks').flush(tasks);
    http.expectOne((request) => request.url === '/api/llm/models/sync-log').flush([]);
    http.expectOne('/api/llm/administration').flush({ providerSettingsLocked: false });
  };

  const cardOrder = (): string[] =>
    Array.from(host.querySelectorAll('.container-profilline > *')).map((element) => element.tagName.toLowerCase() + (element.className.includes('app-card') ? '.app-card' : ''));

  afterEach(() => {
    http.match(USAGE_URL);
    http.verify();
  });

  const USED = { counted: true, inputTokens: 40, outputTokens: 2, calls: 3, failedCalls: 0, estimatedCalls: 0 };
  const usageLine = (): string => textOf(host.querySelector('.usage-line'));

  it('says what was used today on the task card', async () => {
    await open();
    flushStart();
    await settle(fixture);
    http.expectOne(USAGE_URL).flush(USED);
    await settle(fixture);

    expect(textOf(host.querySelector('kc-llm-task-models-card .usage-line'))).toBe(usageLine());
    expect(usageLine()).toBe('Used today: 42 tokens in 3 calls.');
  });

  it('the section projects app cards between the task card and the sync log and emits loaded once', async () => {
    await open();
    flushStart();
    await settle(fixture);

    expect(cardOrder()).toEqual([
      'kc-llm-providers-card',
      'kc-llm-models-card',
      'kc-llm-task-models-card',
      'div.app-card',
      'kc-llm-sync-log-card',
    ]);
    expect(fixture.componentInstance.loadedCount).toBe(1);
  });

  it('lets the status line take no room once there is nothing to say', async () => {
    await open();
    document.body.appendChild(host);
    const status = host.querySelector('.status') as HTMLElement;
    expect(getComputedStyle(status).minHeight).toBe('1.5em');

    flushStart();
    await settle(fixture);

    expect(status.textContent?.trim()).toBe('');
    expect(getComputedStyle(status).minHeight).toBe('0');
    expect(['0', '0px']).toContain(getComputedStyle(status).marginTop);
    host.remove();
  });

  it('projects a marked card before the providers, so it comes first in DOM and tab order', async () => {
    TestBed.configureTestingModule({
      imports: [LeadingCardHostComponent],
      providers: [provideHttpClient(), provideHttpClientTesting(), kcTestConfig(), kcTestTranslation()],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    const leading = TestBed.createComponent(LeadingCardHostComponent);
    host = leading.nativeElement as HTMLElement;
    await settle(leading);
    flushStart();
    await settle(leading);

    expect(cardOrder()).toEqual([
      'div.app-card',
      'kc-llm-providers-card',
      'kc-llm-models-card',
      'kc-llm-task-models-card',
      'div.app-card',
      'kc-llm-sync-log-card',
    ]);
    expect(host.querySelector('.container-profilline > :first-child')?.textContent).toBe('Leading card');
  });

  it('inside a frame only says which model answers, without a control the frame would refuse', async () => {
    TestBed.configureTestingModule({ providers: [{ provide: KC_FRAME_OUTSIDE, useValue: { ownAddress: 'http://localhost:5100' } }] });
    await open();
    http.expectOne('/api/llm/providers').flush([providerOf()]);
    http.expectOne('/api/llm/models').flush([modelOf()]);
    http.expectOne('/api/llm/tasks').flush([taskOf({ effectiveModelName: 'Quill' }), taskOf({ taskKey: 'other', effectiveModelId: null, effectiveModelName: null }), taskOf({ taskKey: 'speech-postprocess', fallbackToDefault: false, effectiveModelId: null, effectiveModelName: null })]);
    await settle(fixture);

    expect(Array.from(host.querySelectorAll('.framed-model')).map(textOf)).toEqual(['Quill', 'No model ready', 'No post-processing']);
    http.expectOne(USAGE_URL).flush({ counted: true, inputTokens: 1, outputTokens: 0, calls: 1, failedCalls: 0, estimatedCalls: 0 });
    await settle(fixture);
    expect(textOf(host.querySelector('.usage-line'))).toBe('Used today: 1 token in 1 call.');
    expect(host.querySelectorAll('button:not(.explanation-toggle):not(.own-page-command), select, input, .app-card')).toHaveLength(0);
    expect(host.querySelector('kc-own-page-note')).toBeNull();
    const opened = vi.spyOn(window, 'open').mockReturnValue(null);
    host.querySelector<HTMLButtonElement>('.own-page-command')!.click();
    expect(opened).toHaveBeenCalledWith('http://localhost:5100/settings', '_blank', 'noopener');
    opened.mockRestore();
    expect(fixture.componentInstance.loadedCount).toBe(1);
  });

  it('shows the intro of the app and its explanation', async () => {
    await open();
    flushStart();
    await settle(fixture);

    expect(textOf(host.querySelector('.intro'))).not.toBe('');
    expect(host.querySelector('kc-explanation')).not.toBeNull();
  });

  it('shows no readiness warning without a default model when every task has its own model', async () => {
    await open();
    flushStart([modelOf({ isDefault: false })], 'ok', [taskOf({ modelId: 'chat', effectiveModelId: 'chat' })]);
    await settle(fixture);

    expect(host.querySelector('.readiness-warning')).toBeNull();
  });

  it('shows the readiness lead and the reason when no default model is chosen', async () => {
    await open();
    flushStart([modelOf({ isDefault: false })]);
    await settle(fixture);

    expect(textOf(host.querySelector('.readiness-warning'))).toContain('no model is chosen as the default');
  });

  it('keeps the steps to a first model on lines of their own', async () => {
    await open();
    flushStart([]);
    await settle(fixture);

    const reason = host.querySelector('.readiness-warning .readiness-reason');
    expect(reason?.textContent).toContain('\n1. ');
    expect(reason?.textContent).toContain('\n3. ');
  });

  it('shows a load error with a reload that loads the lists again', async () => {
    await open();
    flushStart(undefined, 'error');
    await settle(fixture);

    const alert = host.querySelector('.load-error');
    expect(alert).not.toBeNull();
    (alert?.querySelector('button') as HTMLButtonElement).click();
    http.expectOne('/api/llm/providers').flush([providerOf()]);
    http.expectOne('/api/llm/models').flush([modelOf({ isDefault: true })]);
    http.expectOne('/api/llm/tasks').flush([taskOf()]);
    await settle(fixture);

    expect(host.querySelector('.load-error')).toBeNull();
    expect(fixture.componentInstance.loadedCount).toBe(1);
  });

  describe('tasks without a model', () => {
    const unassigned = taskOf({ effectiveModelId: null, effectiveModelName: null });
    const warning = (): HTMLElement => host.querySelector('.readiness-warning') as HTMLElement;
    const useButtons = (): HTMLButtonElement[] => Array.from(warning().querySelectorAll('button.use-model'));

    it('names each of them and takes the only ready model with one click', async () => {
      await open();
      flushStart([modelOf()], 'ok', [unassigned]);
      await settle(fixture);

      expect(textOf(warning())).toContain('No model is chosen yet for “app.task.writing”.');
      expect(useButtons().map(textOf)).toEqual(['Use “Chat” for it']);

      useButtons()[0].click();
      await settle(fixture);
      const put = http.expectOne('/api/llm/tasks/writing');
      expect(put.request.body).toEqual({ modelId: 'chat' });
      put.flush(null, { status: 204, statusText: 'No Content' });
      await settle(fixture);
      http.match(() => true).forEach((request) => request.flush(request.request.url.endsWith('/tasks') ? [taskOf({ modelId: 'chat' })] : request.request.url.endsWith('/providers') ? [providerOf()] : request.request.url.endsWith('/models') ? [modelOf()] : []));
      await settle(fixture);
    });

    it('offers no button when more than one model is ready', async () => {
      await open();
      flushStart([modelOf(), modelOf({ modelId: 'other', modelName: 'Other' })], 'ok', [unassigned]);
      await settle(fixture);

      expect(useButtons()).toEqual([]);
      expect(textOf(warning())).toContain('Choose one in the card “Model per task”.');
    });

    it('says so when no model is ready', async () => {
      await open();
      flushStart([modelOf({ isEnabled: false })], 'ok', [unassigned]);
      await settle(fixture);

      expect(useButtons()).toEqual([]);
      expect(textOf(warning())).toContain('No model is ready yet.');
    });
  });
});
