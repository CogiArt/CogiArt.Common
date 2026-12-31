// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { settle, textOf, typeInto } from '../../../testing/dom.testing';
import { kcTestConfig } from '../../../testing/kc-test-config.testing';
import { kcTestTranslation, useEnglish } from '../../../testing/kc-translation.testing';
import { modelOf, providerOf, taskOf } from '../../../testing/llm-settings.testing';
import { LlmSettingsPageService } from '../../page/llm-settings-page.service';
import { LlmModel } from '../../shared/llm-model.interface';
import { LlmProvider } from '../../shared/llm-provider.interface';
import { LlmTask } from '../../shared/llm-task.interface';
import { KcLlmTaskModelsCardComponent } from './kc-llm-task-models-card.component';
import { CogiArtCommonConfig } from '../../../core';
import { APP_HANDLED_BODY, APP_HANDLED_STATUS, handledByTestApp } from '../../../testing/handled-by-app.testing';

const NO_CONTENT = { status: 204, statusText: 'No Content' };
const CONFLICT = { status: 409, statusText: 'Conflict' };
const TASKS_URL = '/api/llm/tasks';
const USAGE_URL = '/api/llm/usage/today';
const PROVIDERS = [providerOf(), providerOf({ providerId: 'ollama', providerName: 'Ollama', isEnabled: false })];
const MODELS: readonly LlmModel[] = [
  modelOf({ modelId: 'chat', modelName: 'Chat', isDefault: true }),
  modelOf({ modelId: 'reasoner', modelName: 'Reasoner', apiModelId: 'deepseek-reasoner' }),
  modelOf({ modelId: 'off', modelName: 'Off model', isEnabled: false }),
  modelOf({ modelId: 'llama', modelName: 'Llama', apiModelId: 'llama3', providerId: 'ollama' }),
];
const WRITING = taskOf({ taskKey: 'writing', labelKey: 'app.task.writing' });
const CORRECTION = taskOf({
  taskKey: 'speech-correction',
  labelKey: 'ai-settings.task.label.speech-correction',
  fastModelRecommended: true,
  fallbackToDefault: false,
  effectiveModelId: null,
  effectiveModelName: null,
});

const POST_PROCESS = taskOf({
  taskKey: 'speech-postprocess',
  labelKey: 'ai-settings.task.label.speech-postprocess',
  fastModelRecommended: true,
  fallbackToDefault: false,
  effectiveModelId: null,
  effectiveModelName: null,
});

describe('KcLlmTaskModelsCardComponent', () => {
  let fixture: ComponentFixture<KcLlmTaskModelsCardComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;

  const open = async (
    tasks: readonly LlmTask[] = [WRITING, CORRECTION],
    models: readonly LlmModel[] = MODELS,
    providers: readonly LlmProvider[] = PROVIDERS,
    config: Partial<CogiArtCommonConfig> = {},
  ): Promise<void> => {
    TestBed.configureTestingModule({
      imports: [KcLlmTaskModelsCardComponent],
      providers: [provideHttpClient(), provideHttpClientTesting(), LlmSettingsPageService, kcTestConfig(config), kcTestTranslation()],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    TestBed.inject(LlmSettingsPageService).load();
    http.expectOne('/api/llm/providers').flush(providers);
    http.expectOne('/api/llm/models').flush(models);
    http.expectOne(TASKS_URL).flush(tasks);
    fixture = TestBed.createComponent(KcLlmTaskModelsCardComponent);
    host = fixture.nativeElement as HTMLElement;
    await settle(fixture);
  };

  const rows = (): HTMLElement[] => Array.from(host.querySelectorAll('li.task-row'));
  const rowAt = (index: number): HTMLElement => {
    expect(rows().length).toBeGreaterThan(index);
    return rows()[index];
  };
  const selectOf = (row: HTMLElement): HTMLSelectElement => row.querySelector('select') as HTMLSelectElement;
  const optionTexts = (row: HTMLElement): string[] => Array.from(selectOf(row).options).map((option) => textOf(option));
  const selectedText = (row: HTMLElement): string => textOf(selectOf(row).selectedOptions[0] ?? null);
  const choose = async (row: HTMLElement, value: string): Promise<void> => {
    const select = selectOf(row);
    select.value = value;
    select.dispatchEvent(new Event('change'));
    await settle(fixture);
  };

  afterEach(() => {
    http.match(USAGE_URL);
    http.verify();
  });

  const UNPROVEN = { status: 403, statusText: 'no', headers: { 'X-Kc-Fresh-Sign-In': 'required' } };
  const prove = async (): Promise<void> => {
    http.expectOne('/api/session/second-factor').flush({ totpEnabled: false });
    await settle(fixture);
    typeInto(host.querySelector('#kc-step-up-password') as HTMLInputElement, 'secret');
    (host.querySelector('#kc-step-up-submit') as HTMLButtonElement).click();
    await settle(fixture);
    http.expectOne('/api/session/step-up').flush(null);
    await settle(fixture);
  };
  const giveUp = async (): Promise<void> => {
    http.expectOne('/api/session/second-factor').flush({ totpEnabled: false });
    await settle(fixture);
    (host.querySelector('#kc-step-up-cancel') as HTMLButtonElement).click();
    await settle(fixture);
  };

  it('shows the stored choice while the proof is asked, sends the same choice after it and drops it on Cancel', async () => {
    await open([WRITING]);
    const select = (): HTMLSelectElement => selectOf(rowAt(0));
    await choose(rowAt(0), 'reasoner');
    http.expectOne({ method: 'PUT', url: TASKS_URL + '/writing' }).flush(null, UNPROVEN);
    await settle(fixture);
    expect(select().value).toBe('');
    await giveUp();
    expect(rowAt(0).querySelector('[role="alert"]')).toBeNull();

    await choose(rowAt(0), 'reasoner');
    http.expectOne({ method: 'PUT', url: TASKS_URL + '/writing' }).flush(null, UNPROVEN);
    await settle(fixture);
    await prove();
    const repeated = http.expectOne({ method: 'PUT', url: TASKS_URL + '/writing' });
    expect(repeated.request.body).toEqual({ modelId: 'reasoner' });
    repeated.flush(null, NO_CONTENT);
    http.expectOne(TASKS_URL).flush([taskOf({ ...WRITING, modelId: 'reasoner', effectiveModelId: 'reasoner' })]);
    await settle(fixture);
    expect(select().value).toBe('reasoner');
  });

  it('with every task inheriting each select shows Standardmodell with the default name', async () => {
    await open();

    expect(rows().map((row) => textOf(row.querySelector('label')))).toEqual(['app.task.writing', 'Correction of the speech input']);
    expect(rows().map(selectedText)).toEqual(['Default model (Chat)', 'No correction']);
    expect(optionTexts(rowAt(0))).toEqual([
      'Default model (Chat)',
      'Chat · DeepSeek',
      'Reasoner · DeepSeek – slow (reasoning model)',
    ]);
  });

  it('choosing Standardmodell sends null', async () => {
    await open([taskOf({ modelId: 'reasoner', effectiveModelId: 'reasoner', effectiveModelName: 'Reasoner' })]);

    await choose(rowAt(0), '');

    const request = http.expectOne(`${TASKS_URL}/writing`);
    expect(request.request.method).toBe('PUT');
    expect(request.request.body).toEqual({ modelId: null });
    request.flush(null, NO_CONTENT);
    http.expectOne(TASKS_URL).flush([WRITING]);
  });

  it('choosing a model sends its modelId', async () => {
    await open();

    await choose(rowAt(0), 'reasoner');

    const request = http.expectOne(`${TASKS_URL}/writing`);
    expect(request.request.body).toEqual({ modelId: 'reasoner' });
    request.flush(null, NO_CONTENT);
    http.expectOne(TASKS_URL).flush([WRITING]);
  });

  it('a slow model is marked in its option and still selectable', async () => {
    await open();

    const slow = Array.from(selectOf(rowAt(0)).options).find((option) => option.value === 'reasoner');
    expect(textOf(slow ?? null)).toContain('slow (reasoning model)');
    expect(slow?.disabled).toBe(false);
  });

  it('only speech-correction shows the fast-model hint', async () => {
    await open();

    expect(rows().map((row) => textOf(row.querySelector('.fast-hint')))).toEqual(['', 'fast model recommended']);
  });

  it('a disabled stored model shows the disabled text and the default', async () => {
    await open([taskOf({ modelId: 'off', effectiveModelId: 'chat', effectiveModelName: 'Chat' })]);

    expect(selectedText(rowAt(0))).toBe('Default model (Chat)');
    expect(textOf(rowAt(0).querySelector('.disabled-hint'))).toBe('Off model is switched off');
  });

  it('a stored model whose key cannot be read says so instead of "switched off" and that the default answers', async () => {
    await open(
      [taskOf({ modelId: 'llama', effectiveModelId: 'chat', effectiveModelName: 'Chat', keyUnreadableProviderId: 'ollama' })],
      MODELS,
      [providerOf(), providerOf({ providerId: 'ollama', providerName: 'Ollama', keyUnreadable: true })],
    );

    expect(selectedText(rowAt(0))).toBe('Default model (Chat)');
    expect(rowAt(0).querySelector('.disabled-hint')).toBeNull();
    expect(textOf(rowAt(0).querySelector('.key-unreadable-hint'))).toBe(
      'The key of "Ollama" cannot be read, so the default model answers. Enter it again in the card "Providers".',
    );
  });

  it('a task without a model because a key cannot be read says so once, without the general no-model hint', async () => {
    await open(
      [{ ...CORRECTION, modelId: 'llama', keyUnreadableProviderId: 'ollama' }],
      MODELS,
      [providerOf(), providerOf({ providerId: 'ollama', providerName: 'Ollama', keyUnreadable: true })],
    );

    expect(selectedText(rowAt(0))).toBe('No correction');
    expect(rowAt(0).querySelector('.no-model-hint')).toBeNull();
    expect(rowAt(0).querySelector('.disabled-hint')).toBeNull();
    expect(textOf(rowAt(0).querySelector('.key-unreadable-hint'))).toBe(
      'The key of "Ollama" cannot be read, so this task runs without a model. Enter it again in the card "Providers".',
    );
  });

  it('a task that falls back to a default whose key cannot be read names that provider and offers none of its models', async () => {
    await open(
      [taskOf({ effectiveModelId: null, effectiveModelName: null, keyUnreadableProviderId: 'deepseek' })],
      MODELS,
      [providerOf({ keyUnreadable: true })],
    );

    expect(textOf(rowAt(0).querySelector('.key-unreadable-hint'))).toBe(
      'The key of "DeepSeek" cannot be read, so this task runs without a model. Enter it again in the card "Providers".',
    );
    expect(optionTexts(rowAt(0))).toEqual(['Default model (none ready)']);
  });

  it('an API that does not name an unreadable key shows no key hint', async () => {
    await open([taskOf({ modelId: 'off', effectiveModelId: 'chat', effectiveModelName: 'Chat' })]);

    expect(rowAt(0).querySelector('.key-unreadable-hint')).toBeNull();
  });

  it('speech-correction without its own model offers "No correction" first and says that without a model nothing is corrected', async () => {
    await open();

    expect(optionTexts(rowAt(1))).toEqual([
      'No correction',
      'Chat · DeepSeek',
      'Reasoner · DeepSeek – slow (reasoning model)',
    ]);
    expect(textOf(rowAt(1).querySelector('.no-model-hint'))).toBe('No model, no correction');
    expect(textOf(rowAt(1).querySelector('.fast-hint'))).toBe('fast model recommended');
    expect(rowAt(0).querySelector('.no-model-hint')).toBeNull();
  });

  it('speech-postprocess without its own model offers "No post-processing" and says that the text then stays as recognised', async () => {
    await open([WRITING, POST_PROCESS]);

    expect(textOf(rowAt(1).querySelector('label'))).toBe('Post-process speech input (smooth and correct)');
    expect(optionTexts(rowAt(1))[0]).toBe('No post-processing');
    expect(textOf(rowAt(1).querySelector('.no-model-hint'))).toBe(
      'No model: the text stays as recognised, no smoothing and no correction',
    );
    expect(textOf(rowAt(1).querySelector('.fast-hint'))).toBe('fast model recommended');
  });

  it('a switched-off model of speech-correction shows the disabled text and "No correction", never the default', async () => {
    await open([{ ...CORRECTION, modelId: 'off' }]);

    expect(selectedText(rowAt(0))).toBe('No correction');
    expect(textOf(rowAt(0).querySelector('.disabled-hint'))).toBe('Off model is switched off');
    expect(textOf(rowAt(0).querySelector('.no-model-hint'))).toBe('No model, no correction');
  });

  it('speech-correction with a usable model of its own keeps "No correction" as a choice but drops the no-correction hint', async () => {
    await open([{ ...CORRECTION, modelId: 'chat', effectiveModelId: 'chat', effectiveModelName: 'Chat' }]);

    expect(selectedText(rowAt(0))).toBe('Chat · DeepSeek');
    expect(optionTexts(rowAt(0))[0]).toBe('No correction');
    expect(rowAt(0).querySelector('.no-model-hint')).toBeNull();
  });

  it('an app task that does not fall back and has a usable model of its own shows no no-model hint', async () => {
    await open([
      taskOf({
        taskKey: 'summary',
        labelKey: 'app.task.summary',
        fallbackToDefault: false,
        modelId: 'chat',
        effectiveModelId: 'chat',
        effectiveModelName: 'Chat',
      }),
    ]);

    expect(selectedText(rowAt(0))).toBe('Chat · DeepSeek');
    expect(rowAt(0).querySelector('.no-model-hint')).toBeNull();
  });

  it('an app task that does not fall back offers "No model" first', async () => {
    await open([taskOf({ taskKey: 'summary', labelKey: 'app.task.summary', fallbackToDefault: false, effectiveModelId: null, effectiveModelName: null })]);

    expect(selectedText(rowAt(0))).toBe('No model');
    expect(textOf(rowAt(0).querySelector('.no-model-hint'))).toBe('Without a model this task does not run');
  });

  it('an error the app handles itself shows no text and puts the select back to the stored choice', async () => {
    await open([WRITING, CORRECTION], MODELS, PROVIDERS, { errorHandledByApp: handledByTestApp });

    await choose(rowAt(0), 'reasoner');
    http.expectOne(`${TASKS_URL}/writing`).flush(APP_HANDLED_BODY, APP_HANDLED_STATUS);
    await settle(fixture);

    expect(rowAt(0).querySelector('.task-error')).toBeNull();
    expect(selectedText(rowAt(0))).toBe('Default model (Chat)');
    expect(selectOf(rowAt(0)).disabled).toBe(false);
  });

  it('a 409 shows the not-usable text and keeps the old choice', async () => {
    await open();

    await choose(rowAt(0), 'reasoner');
    http.expectOne(`${TASKS_URL}/writing`).flush({ title: 'not usable' }, CONFLICT);
    http.expectOne(TASKS_URL).flush([WRITING, CORRECTION]);
    await settle(fixture);

    expect(textOf(rowAt(0).querySelector('.task-error'))).toBe(
      'This model cannot be used right now: it is switched off, or its provider is switched off or has no key.',
    );
    expect(selectedText(rowAt(0))).toBe('Default model (Chat)');
  });

  it('offers a model of a keyed provider over plain http to another computer only when the app allows it', async () => {
    const gateway = providerOf({ providerId: 'gateway', providerName: 'Gateway', baseUrl: 'http://192.168.1.20:8080/v1/' });
    const models = [...MODELS, modelOf({ modelId: 'gw', modelName: 'Gateway model', apiModelId: 'gw-chat', providerId: 'gateway' })];
    await open([WRITING], models, [...PROVIDERS, gateway]);
    const administration = (allowKeyOverPlainHttp: boolean): void => {
      TestBed.inject(LlmSettingsPageService).loadAdministration();
      http.expectOne('/api/llm/administration').flush({ providerSettingsLocked: false, allowKeyOverPlainHttp });
    };

    administration(false);
    await settle(fixture);
    expect(optionTexts(rowAt(0))).not.toContain('Gateway model · Gateway');

    administration(true);
    await settle(fixture);
    expect(optionTexts(rowAt(0))).toContain('Gateway model · Gateway');
  });

  it('without declared tasks the card renders nothing', async () => {
    await open([]);

    expect(host.innerHTML.replace(/<!--[\s\S]*?-->/g, '').trim()).toBe('');
  });
});
