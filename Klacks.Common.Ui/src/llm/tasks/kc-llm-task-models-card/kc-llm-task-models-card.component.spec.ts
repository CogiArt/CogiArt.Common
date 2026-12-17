// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { settle, textOf } from '../../../testing/dom.testing';
import { kcTestConfig } from '../../../testing/kc-test-config.testing';
import { kcTestTranslation, useEnglish } from '../../../testing/kc-translation.testing';
import { modelOf, providerOf, taskOf } from '../../../testing/llm-settings.testing';
import { LlmSettingsPageService } from '../../page/llm-settings-page.service';
import { LlmModel } from '../../shared/llm-model.interface';
import { LlmTask } from '../../shared/llm-task.interface';
import { KcLlmTaskModelsCardComponent } from './kc-llm-task-models-card.component';

const NO_CONTENT = { status: 204, statusText: 'No Content' };
const CONFLICT = { status: 409, statusText: 'Conflict' };
const TASKS_URL = '/api/llm/tasks';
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
});

describe('KcLlmTaskModelsCardComponent', () => {
  let fixture: ComponentFixture<KcLlmTaskModelsCardComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;

  const open = async (tasks: readonly LlmTask[] = [WRITING, CORRECTION], models: readonly LlmModel[] = MODELS): Promise<void> => {
    TestBed.configureTestingModule({
      imports: [KcLlmTaskModelsCardComponent],
      providers: [provideHttpClient(), provideHttpClientTesting(), LlmSettingsPageService, kcTestConfig(), kcTestTranslation()],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    TestBed.inject(LlmSettingsPageService).load();
    http.expectOne('/api/llm/providers').flush(PROVIDERS);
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

  afterEach(() => http.verify());

  it('with every task inheriting each select shows Standardmodell with the default name', async () => {
    await open();

    expect(rows().map((row) => textOf(row.querySelector('label')))).toEqual(['app.task.writing', 'Correction of the speech input']);
    expect(rows().map(selectedText)).toEqual(['Default model (Chat)', 'Default model (Chat)']);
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

  it('without declared tasks the card renders nothing', async () => {
    await open([]);

    expect(host.innerHTML.replace(/<!--[\s\S]*?-->/g, '').trim()).toBe('');
  });
});
