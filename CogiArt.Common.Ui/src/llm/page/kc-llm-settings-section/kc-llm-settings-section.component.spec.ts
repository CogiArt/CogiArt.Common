// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Component } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { settle, textOf } from '../../../testing/dom.testing';
import { kcTestConfig } from '../../../testing/kc-test-config.testing';
import { kcTestTranslation, useEnglish } from '../../../testing/kc-translation.testing';
import { modelOf, providerOf, taskOf } from '../../../testing/llm-settings.testing';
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

  afterEach(() => http.verify());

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
});
