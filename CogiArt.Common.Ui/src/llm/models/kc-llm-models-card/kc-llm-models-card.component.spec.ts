// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { NgbModal, NgbModalRef } from '@ng-bootstrap/ng-bootstrap';
import { KC_LLM_HOOKS, KcNotifier } from '../../../core';
import { KcConfirmDialogComponent } from '../../../core/dialog';
import { KC_FRAME_OUTSIDE } from '../../../frame/outside/kc-frame-outside.token';
import { settle, textOf, typeInto } from '../../../testing/dom.testing';
import { kcTestConfig } from '../../../testing/kc-test-config.testing';
import { kcTestTranslation, useEnglish } from '../../../testing/kc-translation.testing';
import { modelOf, providerOf, taskOf } from '../../../testing/llm-settings.testing';
import { inModal, modalAccessibleName, modalIsOpen, noAnimationProvider, pressEscapeInModal, renderAll } from '../../../testing/real-modal.testing';
import { LlmSettingsPageService } from '../../page/llm-settings-page.service';
import { LlmModel } from '../../shared/llm-model.interface';
import { LlmProvider } from '../../shared/llm-provider.interface';
import { LlmTask } from '../../shared/llm-task.interface';
import { KcLlmModelAddDialogComponent } from '../model-add-dialog/model-add-dialog.component';
import { KcLlmModelSyncResultDialogComponent } from '../model-sync-result-dialog/model-sync-result-dialog.component';
import { KcLlmModelsCardComponent } from './kc-llm-models-card.component';

const NO_CONTENT = { status: 204, statusText: 'No Content' };
const TASKS_URL = '/api/llm/tasks';
const PROVIDERS = [providerOf(), providerOf({ providerId: 'ollama', providerName: 'Ollama (local)' })];
const MODELS = [
  modelOf({ modelId: 'chat', modelName: 'Chat', isDefault: true }),
  modelOf({ modelId: 'llama', modelName: 'Llama 3', apiModelId: 'meta/llama-3', providerId: 'ollama', isEnabled: false }),
];
/** Only a model that is switched on can become the default. */
const SWITCHED_ON = MODELS.map((model) => ({ ...model, isEnabled: true }));

describe('KcLlmModelsCardComponent', () => {
  let fixture: ComponentFixture<KcLlmModelsCardComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;
  let offerAfterAiStep: ReturnType<typeof vi.fn>;
  let notifier: Required<Pick<KcNotifier, 'error' | 'success'>>;

  beforeEach(() => {
    offerAfterAiStep = vi.fn();
    notifier = { error: vi.fn(), success: vi.fn() };
  });

  const open = async (
    models: readonly LlmModel[] = MODELS,
    providers: readonly LlmProvider[] = PROVIDERS,
    tasks: readonly LlmTask[] = [],
    outside?: object,
  ): Promise<void> => {
    TestBed.configureTestingModule({
      imports: [KcLlmModelsCardComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        LlmSettingsPageService,
        kcTestConfig({ notifier }),
        kcTestTranslation(),
        { provide: KC_LLM_HOOKS, useValue: { afterAiStep: offerAfterAiStep } },
        ...(outside ? [{ provide: KC_FRAME_OUTSIDE, useValue: outside }] : []),
      ],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    TestBed.inject(LlmSettingsPageService).load();
    http.expectOne('/api/llm/providers').flush(providers);
    http.expectOne('/api/llm/models').flush(models);
    http.expectOne(TASKS_URL).flush(tasks);
    fixture = TestBed.createComponent(KcLlmModelsCardComponent);
    host = fixture.nativeElement as HTMLElement;
    await settle(fixture);
  };

  const rows = (): HTMLElement[] => Array.from(host.querySelectorAll('li.model-row'));
  const buttonOf = (row: HTMLElement, label: 'Use as default' | 'Delete'): HTMLButtonElement | undefined =>
    row.querySelector<HTMLButtonElement>(label === 'Delete' ? 'button.delete-button' : 'button.make-default-button') ?? undefined;
  const alertText = (): string => textOf(host.querySelector('[role="alert"]'));
  const mockModal = (result: Promise<unknown>) => {
    const configure = vi.fn();
    const modalOpen = vi
      .spyOn(TestBed.inject(NgbModal), 'open')
      .mockReturnValue({ componentInstance: { configure }, result, dismiss: vi.fn() } as unknown as NgbModalRef);
    return { modalOpen, configure };
  };
  const flushModels = (models: readonly LlmModel[] = MODELS): void => {
    http.match('/api/llm/models').forEach((request) => request.flush(models));
    http.match(TASKS_URL).forEach((request) => request.flush([]));
  };
  const afterClick = async (): Promise<void> => {
    await settle(fixture);
    await Promise.resolve();
    await settle(fixture);
  };

  afterEach(() => http.verify());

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

  it('asks for the proof the server wants and sends the same model change once more, without asking to delete twice', async () => {
    await open();
    const { modalOpen } = mockModal(Promise.resolve(true));
    buttonOf(rows()[1], 'Delete')?.click();
    await afterClick();
    const url = '/api/llm/models/' + MODELS[1].modelId;
    http.expectOne({ method: 'DELETE', url }).flush(null, UNPROVEN);
    await settle(fixture);
    await prove();

    http.expectOne({ method: 'DELETE', url }).flush(null, { status: 204, statusText: 'No Content' });
    flushModels();
    await settle(fixture);
    expect(modalOpen).toHaveBeenCalledTimes(1);
    expect(host.querySelector('kc-step-up-again')).toBeNull();
    expect(alertText()).toBe('');
  });

  describe('a kept call', () => {
    const DELETE_URL = '/api/llm/models/' + MODELS[1].modelId;
    const refusedDelete = async (): Promise<void> => {
      await open();
      mockModal(Promise.resolve(true));
      buttonOf(rows()[1], 'Delete')?.click();
      await afterClick();
      http.expectOne({ method: 'DELETE', url: DELETE_URL }).flush(null, UNPROVEN);
      await settle(fixture);
    };
    const stepText = (): string => textOf(host.querySelector('#kc-step-up-after'));

    it('says what happens after the proof, and Cancel on a deletion sends nothing', async () => {
      await refusedDelete();
      expect(stepText()).toContain(MODELS[1].modelName);
      expect(stepText()).toContain('is deleted');
      expect(alertText()).toBe('');

      await giveUp();

      http.expectNone(DELETE_URL);
      expect(host.querySelector('#kc-step-up-after')).toBeNull();
    });

    it('offers a model that is switched off no default, says what comes first and asks for no proof', async () => {
      await open([modelOf({ modelId: 'chat', isDefault: true }), modelOf({ modelId: 'other', modelName: 'Other', isDefault: false, isEnabled: false })]);
      const button = buttonOf(rows()[1], 'Use as default')!;

      expect(button.disabled).toBe(true);
      expect(textOf(rows()[1])).toContain('Switch the model on first.');
      expect(textOf(rows()[0])).not.toContain('Switch the model on first.');
    });

    it('makes the model the default by itself after the proof', async () => {
      await open(SWITCHED_ON);
      buttonOf(rows()[1], 'Use as default')?.click();
      await settle(fixture);
      const url = DELETE_URL + '/default';
      http.expectOne({ method: 'PUT', url }).flush(null, UNPROVEN);
      await settle(fixture);
      expect(stepText()).toContain('becomes your default model');
      await prove();

      http.expectOne({ method: 'PUT', url }).flush(null, { status: 204, statusText: 'No Content' });
      flushModels();
      await settle(fixture);
      expect(offerAfterAiStep).toHaveBeenCalledTimes(1);
      expect(host.querySelector('#kc-step-up-after')).toBeNull();
    });

    it('drops the waiting deletion when another action starts', async () => {
      await refusedDelete();
      http.expectOne('/api/session/second-factor').flush({ totpEnabled: false });
      (rows()[1].querySelector('button.switch-button') as HTMLButtonElement).click();
      await settle(fixture);
      http.expectOne((request) => request.url.endsWith('/enabled')).flush(null, { status: 204, statusText: 'No Content' });
      flushModels();
      await settle(fixture);

      expect(host.querySelector('#kc-step-up-after')).toBeNull();
      http.expectNone(DELETE_URL);
    });

    it('is dropped after five minutes and says that nothing happened', async () => {
      await open();
      mockModal(Promise.resolve(true));
      vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout'] });
      try {
        buttonOf(rows()[1], 'Delete')?.click();
        await vi.advanceTimersByTimeAsync(0);
        http.expectOne({ method: 'DELETE', url: DELETE_URL }).flush(null, UNPROVEN);
        fixture.detectChanges();
        http.expectOne('/api/session/second-factor').flush({ totpEnabled: false });
        await vi.advanceTimersByTimeAsync(5 * 60 * 1000);
        fixture.detectChanges();
      } finally {
        vi.useRealTimers();
      }

      expect(textOf(host.querySelector('#kc-step-up-lapsed'))).toContain('Nothing was changed');
      expect(host.querySelector('#kc-step-up-after')).toBeNull();
      expect(host.querySelector('#kc-step-up-password')).toBeNull();
    });

    it('does not let the model update and a change run at the same time', async () => {
      await open();
      const sync = (): HTMLButtonElement => host.querySelector('button.sync-models') as HTMLButtonElement;
      const switchButton = (): HTMLButtonElement => rows()[1].querySelector('button.switch-button') as HTMLButtonElement;
      switchButton().click();
      await settle(fixture);
      expect(sync().disabled).toBe(true);
      sync().click();
      http.expectNone((request) => request.url.includes('sync'));
      http.expectOne((request) => request.url.endsWith('/enabled')).flush(null, { status: 204, statusText: 'No Content' });
      flushModels();
      await settle(fixture);

      sync().click();
      await settle(fixture);
      expect(switchButton().disabled).toBe(true);
      switchButton().click();
      http.expectNone((request) => request.url.endsWith('/enabled'));
      http.expectOne((request) => request.method === 'POST' && request.url.includes('sync')).flush(null, { status: 409, statusText: 'Conflict' });
      await settle(fixture);
    });
  });

  it('leaves the switch as it was when the owner gives up, and shows the step for the model update too', async () => {
    await open();
    const stateOf = (): string => textOf(rows()[1].querySelector('.enabled-state'));
    const before = stateOf();
    (rows()[1].querySelector('button.switch-button') as HTMLButtonElement).click();
    await settle(fixture);
    http.expectOne((request) => request.url.endsWith('/enabled')).flush(null, UNPROVEN);
    await settle(fixture);
    await giveUp();
    expect(stateOf()).toBe(before);
    expect(alertText()).toBe('');

    (host.querySelector('button.sync-models') as HTMLButtonElement).click();
    await settle(fixture);
    const update = http.expectOne((request) => request.method === 'POST' && request.url.includes('sync'));
    update.flush(null, UNPROVEN);
    flushModels();
    http.match((request) => request.url.includes('sync')).forEach((request) => request.flush([]));
    await settle(fixture);
    await prove();
    const again = http.expectOne((request) => request.method === 'POST' && request.url === update.request.url);
    again.flush(null, { status: 409, statusText: 'Conflict' });
    await settle(fixture);
  });

  describe('the search by name', () => {
    const search = (): HTMLInputElement => host.querySelector('.card-head input[type="search"]') as HTMLInputElement;
    const MANY = [...MODELS, ...Array.from({ length: 8 }, (_, index) => ({ ...MODELS[0], modelId: `extra-${index}`, modelName: `Extra ${index}`, isDefault: false }))];

    it('is not offered for a short list', async () => {
      await open();

      expect(search()).toBeNull();
    });

    it('sits in the header beside the commands and filters the models by name', async () => {
      await open(MANY);

      expect(search().placeholder).toBe('Enter name');
      expect(host.querySelector('.card-head .sync-models')).not.toBeNull();
      typeInto(search(), 'llama');
      await settle(fixture);

      expect(rows().map((row) => textOf(row.querySelector('.name')))).toEqual(['Llama 3']);
    });

    it('says when nothing matches', async () => {
      await open(MANY);

      typeInto(search(), 'gemini');
      await settle(fixture);

      expect(rows().length).toBe(0);
      expect(textOf(host.querySelector('.no-match'))).toBe('No entry matches "gemini".');
    });
  });

  describe('the missing default model', () => {
    const NO_DEFAULT = [modelOf({ isDefault: false })];
    const OWN = taskOf({ modelId: 'chat', effectiveModelId: 'chat' });

    it('does not warn when every task that would use it has its own model', async () => {
      await open(NO_DEFAULT, PROVIDERS, [OWN]);

      expect(host.querySelector('.no-default')).toBeNull();
    });

    it('warns when one of those tasks has no model of its own', async () => {
      await open(NO_DEFAULT, PROVIDERS, [OWN, taskOf({ taskKey: 'summary', effectiveModelId: null })]);

      expect(host.querySelector('.no-default')).not.toBeNull();
    });
  });

  describe('the scope of the default model', () => {
    const scope = (): string => textOf(host.querySelector('.default-scope'));
    const WRITING = taskOf({ taskKey: 'writing', labelKey: 'app.task.writing' });
    const SUMMARY = taskOf({ taskKey: 'summary', labelKey: 'app.task.summary' });
    const SPEECH = taskOf({
      taskKey: 'speech-postprocess',
      labelKey: 'ai-settings.task.label.speech-postprocess',
      fallbackToDefault: false,
      effectiveModelId: null,
      effectiveModelName: null,
    });

    it('says that the star applies only to tasks without their own model and lists them, never a task that does not fall back', async () => {
      await open(MODELS, PROVIDERS, [WRITING, { ...SUMMARY, modelId: 'llama', effectiveModelId: 'llama' }, SPEECH]);

      expect(scope()).toBe(
        'The star marks the default model. It applies only to tasks without a model of their own. Without a model of their own right now: app.task.writing',
      );
    });

    it('lists a task whose own model cannot answer, as it runs on the default model', async () => {
      await open(MODELS, PROVIDERS, [WRITING, { ...SUMMARY, modelId: 'llama', effectiveModelId: 'chat' }]);

      expect(scope()).toContain('Without a model of their own right now: app.task.writing, app.task.summary');
    });

    it('says that every task has its own model when none is left', async () => {
      await open(MODELS, PROVIDERS, [{ ...WRITING, modelId: 'llama', effectiveModelId: 'llama' }, SPEECH]);

      expect(scope()).toBe(
        'The star marks the default model. It applies only to tasks without a model of their own. Every task has its own model right now.',
      );
    });

    it('says only the first sentence when the app declares no task that could use it', async () => {
      await open(MODELS, PROVIDERS, [SPEECH]);

      expect(scope()).toBe('The star marks the default model. It applies only to tasks without a model of their own.');
    });

    it('is not shown while there is no model', async () => {
      await open([], PROVIDERS, [WRITING]);

      expect(host.querySelector('.default-scope')).toBeNull();
    });
  });

  describe('the list', () => {
    it('shows name, provider with the model at the provider, the default star and the enabled state', async () => {
      await open();

      expect(host.querySelector('h3')?.textContent?.trim()).toBe('Models');
      expect(textOf(rows()[0].querySelector('.name'))).toBe('Chat');
      expect(textOf(rows()[0].querySelector('.detail'))).toBe('DeepSeek · deepseek-chat');
      expect(textOf(rows()[0].querySelector('.default-mark'))).toBe('Default');
      expect(textOf(rows()[0].querySelector('.enabled-state'))).toBe('Enabled: Yes');
      expect(textOf(rows()[1].querySelector('.name'))).toBe('Llama 3');
      expect(textOf(rows()[1].querySelector('.detail'))).toBe('Ollama (local) · meta/llama-3');
      expect(rows()[1].querySelector('.default-mark')).toBeNull();
      expect(textOf(rows()[1].querySelector('.enabled-state'))).toBe('Enabled: No');
      expect(rows()[1].querySelector('.enabled-state')?.getAttribute('title')).toBe('Model switched off');
    });

    it('draws the default as a filled star and any other model as an outline star on a command', async () => {
      await open();

      expect(rows()[0].querySelector('.default-mark svg path')?.getAttribute('fill')).toBe('currentColor');
      expect(rows()[1].querySelector('button.make-default-button svg path')?.getAttribute('fill')).toBe('none');
    });

    it('offers "use as default" for every model except the default one, which is no button', async () => {
      await open();

      expect(buttonOf(rows()[0], 'Use as default')).toBeUndefined();
      expect(rows()[0].querySelector('.default-mark')?.tagName).not.toBe('BUTTON');
      expect(buttonOf(rows()[1], 'Use as default')).toBeDefined();
    });

    it('offers no delete for the default model, which cannot be deleted', async () => {
      await open();

      expect(buttonOf(rows()[0], 'Delete')).toBeUndefined();
      expect(buttonOf(rows()[1], 'Delete')).toBeDefined();
    });

    it('names the model in the tooltip and the accessible name of its icon commands, which have no text', async () => {
      await open();

      const makeDefault = buttonOf(rows()[1], 'Use as default') as HTMLButtonElement;
      const remove = buttonOf(rows()[1], 'Delete') as HTMLButtonElement;
      expect(makeDefault.getAttribute('aria-label')).toBe('Use model "Llama 3" as default');
      expect(makeDefault.getAttribute('title')).toBe('Use model "Llama 3" as default');
      expect(remove.getAttribute('aria-label')).toBe('Delete model "Llama 3"');
      expect(remove.getAttribute('title')).toBe('Delete model "Llama 3"');
      expect(textOf(makeDefault)).toBe('');
      expect(textOf(remove)).toBe('');
    });

    it('says what to do when there is no model', async () => {
      await open([]);

      expect(textOf(host.querySelector('.empty'))).toContain('No model yet');
    });

    it('warns when models exist but none is the default', async () => {
      await open([modelOf({ isDefault: false })]);

      expect(textOf(host.querySelector('.no-default'))).toContain('No model is chosen as the default');
    });

    it('does not warn when a default exists', async () => {
      await open();

      expect(host.querySelector('.no-default')).toBeNull();
    });
  });

  describe('use as default', () => {
    it('offers no other default while the default comes from the linked app, and says so', async () => {
      await open(MODELS, PROVIDERS.map((provider) => ({ ...provider, isShared: provider.providerId === MODELS[0].providerId })));

      expect(rows().some((row) => buttonOf(row, 'Use as default') !== undefined)).toBe(false);
      expect(textOf(host.querySelector('.default-shared'))).toBe('The default model is the one of the linked app.');
    });

    it('offers another default once the one from the linked app is switched off', async () => {
      await open(
        MODELS.map((model) => ({ ...model, isEnabled: model.isDefault ? false : model.isEnabled })),
        PROVIDERS.map((provider) => ({ ...provider, isShared: provider.providerId === MODELS[0].providerId })),
      );

      expect(rows().some((row) => buttonOf(row, 'Use as default') !== undefined)).toBe(true);
      expect(host.querySelector('.default-shared')).toBeNull();
    });

    it('offers another default once the provider of the shared one is switched off', async () => {
      await open(
        MODELS,
        PROVIDERS.map((provider) => ({
          ...provider,
          isShared: provider.providerId === MODELS[0].providerId,
          isEnabled: provider.providerId !== MODELS[0].providerId,
        })),
      );

      expect(rows().some((row) => buttonOf(row, 'Use as default') !== undefined)).toBe(true);
      expect(host.querySelector('.default-shared')).toBeNull();
    });

    it('sends PUT .../default and reloads the models', async () => {
      await open(SWITCHED_ON);

      buttonOf(rows()[1], 'Use as default')?.click();
      await settle(fixture);
      http.expectOne({ method: 'PUT', url: '/api/llm/models/llama/default' }).flush(null, NO_CONTENT);
      flushModels([modelOf({ modelId: 'chat', isDefault: false }), modelOf({ modelId: 'llama', modelName: 'Llama 3', providerId: 'ollama', isDefault: true })]);
      await settle(fixture);

      expect(alertText()).toBe('');
      expect(textOf(rows()[1].querySelector('.default-mark'))).toBe('Default');
      expect(offerAfterAiStep).toHaveBeenCalledTimes(1);
    });

    it('explains in plain words what to check when the model cannot become the default', async () => {
      await open(SWITCHED_ON);

      buttonOf(rows()[1], 'Use as default')?.click();
      await settle(fixture);
      http.expectOne({ method: 'PUT', url: '/api/llm/models/llama/default' }).flush(null, { status: 409, statusText: 'Conflict' });
      flushModels();
      await settle(fixture);

      expect(alertText()).toContain('cannot become the default right now');
      expect(alertText()).toContain('provider is switched on, has a key and an allowed address');
      expect(alertText()).toContain('model itself is switched on');
      expect(offerAfterAiStep).not.toHaveBeenCalled();
    });

    it('drops the text of a refusal as soon as the next action starts, also the add dialog', async () => {
      await open(SWITCHED_ON);
      buttonOf(rows()[1], 'Use as default')?.click();
      await settle(fixture);
      http.expectOne({ method: 'PUT', url: '/api/llm/models/llama/default' }).flush(null, { status: 409, statusText: 'Conflict' });
      flushModels();
      await settle(fixture);
      expect(alertText()).toContain('cannot become the default right now');
      mockModal(new Promise(() => undefined));

      (host.querySelector('.add-model') as HTMLButtonElement).click();
      await settle(fixture);

      expect(alertText()).toBe('');
    });

    it('sends one request and disables the buttons while it runs', async () => {
      await open(SWITCHED_ON);

      buttonOf(rows()[1], 'Use as default')?.click();
      await settle(fixture);
      buttonOf(rows()[1], 'Use as default')?.click();
      await settle(fixture);

      const requests = http.match({ method: 'PUT', url: '/api/llm/models/llama/default' });
      expect(requests.length).toBe(1);
      expect(Array.from(host.querySelectorAll('li.model-row button')).every((button) => (button as HTMLButtonElement).disabled)).toBe(true);
      requests[0].flush(null, NO_CONTENT);
      flushModels();
    });
  });

  describe('delete', () => {
    it('asks first, with the name of the model, and sends nothing before the answer', async () => {
      await open();
      const { modalOpen, configure } = mockModal(new Promise(() => undefined));

      buttonOf(rows()[1], 'Delete')?.click();
      await settle(fixture);

      expect(modalOpen.mock.calls[0][0]).toBe(KcConfirmDialogComponent);
      expect(configure).toHaveBeenCalledWith({
        titleKey: 'ai-settings.model.delete-title',
        messageKey: 'ai-settings.model.delete-message',
        messageParams: { name: 'Llama 3' },
        confirmKey: 'ai-settings.model.delete',
      });
      http.expectNone({ method: 'DELETE', url: '/api/llm/models/llama' });
    });

    it('sends nothing when the question is cancelled, and allows the next action', async () => {
      await open();
      mockModal(Promise.reject(new Error('dismissed')));

      buttonOf(rows()[1], 'Delete')?.click();
      await afterClick();

      http.expectNone({ method: 'DELETE', url: '/api/llm/models/llama' });
      expect((buttonOf(rows()[1], 'Delete') as HTMLButtonElement).disabled).toBe(false);
    });

    it('deletes after the confirmation and reloads the models', async () => {
      await open();
      mockModal(Promise.resolve(true));

      buttonOf(rows()[1], 'Delete')?.click();
      await afterClick();
      http.expectOne({ method: 'DELETE', url: '/api/llm/models/llama' }).flush(null, NO_CONTENT);
      flushModels([MODELS[0]]);
      await settle(fixture);

      expect(rows().length).toBe(1);
      expect(alertText()).toBe('');
    });
  });

  describe('focus after a confirmed delete', () => {
    it('moves to the card heading, never onto a destructive button', async () => {
      await open();
      mockModal(Promise.resolve(true));
      const trash = buttonOf(rows()[1], 'Delete') as HTMLButtonElement;

      trash.focus();
      trash.click();
      await afterClick();
      http.expectOne({ method: 'DELETE', url: '/api/llm/models/llama' }).flush(null, NO_CONTENT);
      flushModels([MODELS[0]]);
      await settle(fixture);

      expect(document.activeElement).toBe(host.querySelector('#kc-models-title'));
    });
  });

  describe('add', () => {
    it('opens the add dialog with the injector of the page', async () => {
      await open();
      const { modalOpen } = mockModal(Promise.resolve(true));

      (host.querySelector('.add-model') as HTMLButtonElement).click();

      expect(modalOpen.mock.calls[0][0]).toBe(KcLlmModelAddDialogComponent);
      expect(modalOpen.mock.calls[0][1]?.injector).toBeDefined();
    });

    it('is a plus icon in the header with a tooltip and an accessible name, no text', async () => {
      await open();

      const add = host.querySelector('.card-head button.add-model') as HTMLButtonElement;
      expect(add.getAttribute('title')).toBe('Add model');
      expect(add.getAttribute('aria-label')).toBe('Add model');
      expect(textOf(add)).toBe('');
      expect(add.querySelector('svg')).not.toBeNull();
    });

    it('is marked as the next step while no model exists but a provider does', async () => {
      await open([]);
      expect(host.querySelector('button.add-model')?.classList.contains('tone-attention')).toBe(true);
    });

    it('is not marked when a model exists', async () => {
      await open();
      expect(host.querySelector('button.add-model')?.classList.contains('tone-attention')).toBe(false);
    });

    it('is not marked without a provider, where it cannot be used', async () => {
      await open([], []);
      expect(host.querySelector('button.add-model')?.classList.contains('tone-attention')).toBe(false);
    });

    it('cannot be used without a provider', async () => {
      await open([], []);

      expect((host.querySelector('.add-model') as HTMLButtonElement).disabled).toBe(true);
    });
  });

  describe('the model switch', () => {
    const switchOf = (row: HTMLElement): HTMLButtonElement => row.querySelector('button.switch-button') as HTMLButtonElement;
    const OTHER_ON = modelOf({ modelId: 'other', modelName: 'Other', apiModelId: 'other-api', isEnabled: true });
    const LIST = [MODELS[0], MODELS[1], OTHER_ON];

    it('is an icon command in every row, named with the action and the model, with no text', async () => {
      await open(LIST);

      const off = switchOf(rows()[1]);
      expect(off.getAttribute('aria-label')).toBe('Switch on model "Llama 3"');
      expect(off.getAttribute('title')).toBe('Switch on model "Llama 3"');
      expect(textOf(off)).toBe('');
      expect(off.querySelector('svg')).not.toBeNull();
      const on = switchOf(rows()[2]);
      expect(on.getAttribute('aria-label')).toBe('Switch off model "Other"');
      expect(on.disabled).toBe(false);
    });

    it('marks a switched-on model as active and a switched-off one as plain, and keeps the state as icon and text', async () => {
      await open(LIST);

      expect(switchOf(rows()[2]).classList.contains('tone-active')).toBe(true);
      expect(switchOf(rows()[1]).classList.contains('tone-active')).toBe(false);
      expect(textOf(rows()[1].querySelector('.enabled-state'))).toBe('Enabled: No');
      expect(textOf(rows()[2].querySelector('.enabled-state'))).toBe('Enabled: Yes');
    });

    it('cannot switch the default model off, says why in its name and tooltip, and sends nothing', async () => {
      await open(LIST);

      const blocked = switchOf(rows()[0]);
      expect(blocked.disabled).toBe(false);
      expect(blocked.getAttribute('aria-disabled')).toBe('true');
      expect(blocked.getAttribute('title')).toBe('The default model "Chat" cannot be switched off. Choose another one as default first.');
      expect(blocked.getAttribute('aria-label')).toBe(blocked.getAttribute('title'));
      blocked.click();
      await settle(fixture);
      http.expectNone({ method: 'PUT', url: '/api/llm/models/chat/enabled' });
    });

    it('can switch a default model that is off on again', async () => {
      await open([modelOf({ modelId: 'chat', isDefault: true, isEnabled: false })]);

      const button = switchOf(rows()[0]);
      expect(button.disabled).toBe(false);
      expect(button.hasAttribute('aria-disabled')).toBe(false);
      expect(button.getAttribute('aria-label')).toBe('Switch on model "Chat"');
    });

    it('switches a model on with PUT .../enabled { isEnabled: true } and reloads the models', async () => {
      await open(LIST);

      switchOf(rows()[1]).click();
      await settle(fixture);
      const request = http.expectOne({ method: 'PUT', url: '/api/llm/models/llama/enabled' });
      expect(request.request.body).toEqual({ isEnabled: true });
      request.flush(null, NO_CONTENT);
      flushModels([MODELS[0], modelOf({ ...MODELS[1], isEnabled: true }), OTHER_ON]);
      await settle(fixture);

      expect(alertText()).toBe('');
      expect(textOf(rows()[1].querySelector('.enabled-state'))).toBe('Enabled: Yes');
      expect(switchOf(rows()[1]).getAttribute('aria-label')).toBe('Switch off model "Llama 3"');
    });

    it('switches a model off with { isEnabled: false }', async () => {
      await open(LIST);

      switchOf(rows()[2]).click();
      await settle(fixture);
      const request = http.expectOne({ method: 'PUT', url: '/api/llm/models/other/enabled' });
      expect(request.request.body).toEqual({ isEnabled: false });
      request.flush(null, NO_CONTENT);
      flushModels(LIST);
    });

    it('disabling a model reloads the task list', async () => {
      await open(LIST);
      const page = TestBed.inject(LlmSettingsPageService);

      switchOf(rows()[2]).click();
      await settle(fixture);
      http.expectOne({ method: 'PUT', url: '/api/llm/models/other/enabled' }).flush(null, NO_CONTENT);
      http.expectOne('/api/llm/models').flush(LIST);
      const tasks = http.expectOne(TASKS_URL);
      expect(tasks.request.method).toBe('GET');
      tasks.flush([taskOf({ taskKey: 'speech-correction', modelId: 'other', effectiveModelId: 'chat', effectiveModelName: 'Chat' })]);
      await settle(fixture);

      expect(page.tasks().map((task) => task.modelId)).toEqual(['other']);
    });

    it('says that the model is gone on a 404 and reloads the list', async () => {
      await open(LIST);

      switchOf(rows()[1]).click();
      await settle(fixture);
      http.expectOne({ method: 'PUT', url: '/api/llm/models/llama/enabled' }).flush(null, { status: 404, statusText: 'Not Found' });
      flushModels([MODELS[0]]);
      await settle(fixture);

      expect(alertText()).toContain('This model no longer exists. The list has been reloaded.');
      expect(rows().length).toBe(1);
    });

    it('maps a 409 to the text that the default model cannot be switched off', async () => {
      await open([modelOf({ modelId: 'chat', isDefault: false })]);

      switchOf(rows()[0]).click();
      await settle(fixture);
      http.expectOne({ method: 'PUT', url: '/api/llm/models/chat/enabled' }).flush(null, { status: 409, statusText: 'Conflict' });
      flushModels([modelOf({ modelId: 'chat', isDefault: true })]);
      await settle(fixture);

      expect(alertText()).toContain('The default model cannot be switched off');
    });

    it('gives the generic text on a 400', async () => {
      await open(LIST);

      switchOf(rows()[1]).click();
      await settle(fixture);
      http.expectOne({ method: 'PUT', url: '/api/llm/models/llama/enabled' }).flush(null, { status: 400, statusText: 'Bad Request' });
      await settle(fixture);

      expect(alertText()).toContain('That did not work');
    });

    it('sends one request and disables every command of the rows while it runs', async () => {
      await open(LIST);

      switchOf(rows()[1]).click();
      await settle(fixture);
      switchOf(rows()[1]).click();
      await settle(fixture);

      const requests = http.match({ method: 'PUT', url: '/api/llm/models/llama/enabled' });
      expect(requests.length).toBe(1);
      expect(Array.from(host.querySelectorAll('li.model-row button')).every((button) => (button as HTMLButtonElement).disabled)).toBe(true);
      requests[0].flush(null, NO_CONTENT);
      flushModels(LIST);
    });

    it('says in the state tooltip that a model of a switched-off provider is used only when its provider is on', async () => {
      await open([MODELS[0], modelOf({ modelId: 'llama', providerId: 'ollama', isEnabled: true })], [PROVIDERS[0], providerOf({ providerId: 'ollama', isEnabled: false })]);

      expect(rows()[1].querySelector('.enabled-state')?.getAttribute('title')).toBe('Model switched on, but it is only used once its provider is switched on');
      expect(rows()[0].querySelector('.enabled-state')?.getAttribute('title')).toBe('Model switched on');
    });

    it('can switch a model of a switched-off provider on', async () => {
      await open(
        [MODELS[0], modelOf({ modelId: 'llama', providerId: 'ollama', isEnabled: false })],
        [PROVIDERS[0], providerOf({ providerId: 'ollama', isEnabled: false })],
      );

      expect(switchOf(rows()[1]).disabled).toBe(false);
    });
  });

  describe('the model update', () => {
    const SYNC = { method: 'POST', url: '/api/llm/models/sync' } as const;
    const SYNC_LOG = '/api/llm/models/sync-log?limit=20';
    const syncButton = (): HTMLButtonElement => host.querySelector('button.sync-models') as HTMLButtonElement;
    const statusText = (): string => textOf(host.querySelector('.sync-status'));
    const ANSWER = {
      syncedAt: '2026-11-29T10:00:00Z',
      providers: [{ providerId: 'deepseek', newModelsCount: 1, failedModelsCount: 0, deactivatedModelsCount: 0, skipped: null, listIncomplete: false }],
    };
    const flushReloads = (): void => {
      flushModels();
      http.match(SYNC_LOG).forEach((request) => request.flush([]));
    };
    const clickSync = async (): Promise<void> => {
      syncButton().click();
      await settle(fixture);
    };

    it('is an icon-only command in the header with a tooltip and an accessible name, and a hint that it describes', async () => {
      await open();

      expect(syncButton().getAttribute('title')).toBe('Update models');
      expect(syncButton().getAttribute('aria-label')).toBe('Update models');
      expect(textOf(syncButton())).toBe('');
      expect(syncButton().querySelector('svg')).not.toBeNull();
      expect(syncButton().disabled).toBe(false);
      expect(syncButton().getAttribute('aria-busy')).toBe('false');
      const hintId = syncButton().getAttribute('aria-describedby') as string;
      const hint = textOf(host.querySelector(`#${hintId}`));
      expect(hint).toContain('test call that counts against the daily token budget');
      expect(hint).toContain('only models that it created itself and that the provider no longer lists');
      expect(hint).toContain('only when the provider delivered a complete, non-empty list');
      expect(hint).toContain('never the default model');
      expect(hint).toContain('Models that you added or switched on or off by hand are never touched again.');
    });

    it('is off without a provider', async () => {
      await open([], []);

      expect(syncButton().disabled).toBe(true);
    });

    it('says nothing while no update runs', async () => {
      await open();

      expect(statusText()).toBe('');
      expect(host.querySelector('.sync-status')?.getAttribute('role')).toBe('status');
    });

    it('sends one POST without a body, is disabled and busy with a spinner, and says that the providers are asked', async () => {
      await open();
      const before = syncButton().querySelector('svg')?.getAttribute('data-icon');

      await clickSync();

      const request = http.expectOne(SYNC);
      expect(request.request.body).toBeNull();
      expect(syncButton().disabled).toBe(true);
      expect(syncButton().getAttribute('aria-busy')).toBe('true');
      expect(syncButton().querySelector('svg')?.getAttribute('data-icon')).toBe('spinner');
      expect(syncButton().querySelector('svg')?.getAttribute('data-icon')).not.toBe(before);
      expect(statusText()).toBe(
        'TestApp is asking the providers. This can take several minutes. Stay on this page; leaving it ends the update.',
      );
      mockModal(new Promise(() => undefined));
      request.flush(ANSWER);
      flushReloads();
    });

    it('sends only one request on a double click', async () => {
      await open();

      syncButton().click();
      syncButton().click();
      await settle(fixture);

      const requests = http.match(SYNC);
      expect(requests.length).toBe(1);
      mockModal(new Promise(() => undefined));
      requests[0].flush(ANSWER);
      flushReloads();
    });

    it('opens the result dialog with the answer, reloads the models and the log, and is free again', async () => {
      await open();
      const { modalOpen, configure } = mockModal(new Promise(() => undefined));
      await clickSync();

      http.expectOne(SYNC).flush(ANSWER);
      http.expectOne('/api/llm/models').flush(MODELS);
      http.expectOne(TASKS_URL).flush([]);
      http.expectOne(SYNC_LOG).flush([]);
      await settle(fixture);

      expect(modalOpen.mock.calls[0][0]).toBe(KcLlmModelSyncResultDialogComponent);
      expect(modalOpen.mock.calls[0][1]?.injector).toBeDefined();
      expect(configure).toHaveBeenCalledWith(ANSWER);
      expect(syncButton().disabled).toBe(false);
      expect(syncButton().getAttribute('aria-busy')).toBe('false');
      expect(statusText()).toBe('');
      expect(alertText()).toBe('');
    });

    it('puts the focus back on the update command when the result dialog is closed', async () => {
      await open();
      let closeDialog: () => void = () => undefined;
      mockModal(new Promise<void>((resolve) => (closeDialog = resolve)));
      await clickSync();
      http.expectOne(SYNC).flush(ANSWER);
      flushReloads();
      await settle(fixture);
      (document.activeElement as HTMLElement | null)?.blur();

      expect(offerAfterAiStep).not.toHaveBeenCalled();

      closeDialog();
      await afterClick();

      expect(document.activeElement).toBe(syncButton());
      expect(offerAfterAiStep).toHaveBeenCalledTimes(1);
    });

    it('says in words that an update is already running on a 409, with no dialog', async () => {
      await open();
      const { modalOpen } = mockModal(new Promise(() => undefined));
      await clickSync();

      http.expectOne(SYNC).flush(null, { status: 409, statusText: 'Conflict' });
      await settle(fixture);

      expect(alertText()).toBe('A model update is already running.');
      expect(modalOpen).not.toHaveBeenCalled();
      expect(syncButton().disabled).toBe(false);
      http.expectNone('/api/llm/models');
      http.expectNone(SYNC_LOG);
    });

    it('says that the app does not answer on 0, and gives the generic text on a 500', async () => {
      await open();
      await clickSync();
      http.expectOne(SYNC).error(new ProgressEvent('error'));
      await settle(fixture);
      expect(alertText()).toContain('TestApp does not answer');
      flushReloads();

      await clickSync();
      http.expectOne(SYNC).flush(null, { status: 500, statusText: 'Server Error' });
      await settle(fixture);
      expect(alertText()).toContain('That did not work');
      flushReloads();
    });

    it('says nothing on a 401, because the sign-in page takes over, and opens no dialog', async () => {
      await open();
      const { modalOpen } = mockModal(new Promise(() => undefined));
      await clickSync();

      http.expectOne(SYNC).flush(null, { status: 401, statusText: 'Unauthorized' });
      await settle(fixture);

      expect(alertText()).toBe('');
      expect(modalOpen).not.toHaveBeenCalled();
    });

    it('drops the text of an earlier refusal as soon as the next update starts', async () => {
      await open();
      await clickSync();
      http.expectOne(SYNC).flush(null, { status: 409, statusText: 'Conflict' });
      await settle(fixture);
      expect(alertText()).not.toBe('');

      await clickSync();

      expect(alertText()).toBe('');
      mockModal(new Promise(() => undefined));
      http.expectOne(SYNC).flush(ANSWER);
      flushReloads();
    });

    it('opens no dialog and shows nothing when the card ends during the request, and the request is dropped', async () => {
      await open();
      const { modalOpen } = mockModal(new Promise(() => undefined));
      await clickSync();
      const request = http.expectOne(SYNC);

      fixture.destroy();

      expect(request.cancelled).toBe(true);
      expect(modalOpen).not.toHaveBeenCalled();
      http.expectNone('/api/llm/models');
      expect(TestBed.inject(LlmSettingsPageService).modelSyncRunning()).toBe(false);
    });
  });

  describe('inside a frame', () => {
    const confirm = vi.fn(() => Promise.resolve());
    const framed = async (providers: readonly LlmProvider[] = PROVIDERS, models = MODELS): Promise<void> => {
      confirm.mockClear();
      await open(models, providers, [], { confirm });
      fixture.componentRef.setInput('windowAt', 'home');
      await settle(fixture);
    };
    const reread = async (): Promise<void> => {
      await afterClick();
      http.expectOne('/api/llm/providers').flush(PROVIDERS);
      flushModels();
      await settle(fixture);
    };

    it.each(['proof', 'own-page'])('opens the protected window for a default the frame was refused with "%s", then reads again', async (demand) => {
      await framed(PROVIDERS, SWITCHED_ON);

      buttonOf(rows()[1], 'Use as default')!.click();
      await settle(fixture);
      http.expectOne({ method: 'PUT', url: '/api/llm/models/id-llama/default' }).flush(null, { status: 403, statusText: 'no', headers: { 'X-Kc-Fresh-Sign-In': demand } });
      await reread();

      expect(confirm).toHaveBeenCalledWith({ at: 'home', kind: 'model-default', ref: 'id-llama' });
      expect(host.querySelector('[role="alert"] .error-text')).toBeNull();
      expect(rows()[0].querySelector('button.make-default-button')).toBeNull();
    });

    it('opens the protected window for a refused switch, and the switch shows the server value after a cancel', async () => {
      await framed();
      const switchButton = (): HTMLButtonElement => rows()[1].querySelector('button.switch-button') as HTMLButtonElement;
      const before = switchButton().getAttribute('aria-label');

      switchButton().click();
      await settle(fixture);
      http.expectOne({ method: 'PUT', url: '/api/llm/models/id-llama/enabled' }).flush(null, { status: 403, statusText: 'no', headers: { 'X-Kc-Fresh-Sign-In': 'own-page' } });
      await reread();

      expect(confirm).toHaveBeenCalledWith({ at: 'home', kind: 'model-switch', ref: 'on-id-llama' });
      expect(switchButton().getAttribute('aria-label')).toBe(before);
    });

    it('leaves the switch and the default of a model of a switched-off provider alone and says why', async () => {
      await framed([providerOf(), providerOf({ providerId: 'ollama', providerName: 'Ollama (local)', isEnabled: false })]);

      expect((rows()[1].querySelector('button.switch-button') as HTMLButtonElement).disabled).toBe(true);
      expect(buttonOf(rows()[1], 'Use as default')!.disabled).toBe(true);
      expect(textOf(rows()[1].querySelector('.provider-first'))).toBe('Switch the provider on first.');
      expect(confirm).not.toHaveBeenCalled();
    });

    it('offers a model of a provider that is on while the default is at one that is off', async () => {
      await framed([providerOf({ isEnabled: false }), providerOf({ providerId: 'ollama', providerName: 'Ollama (local)' })], SWITCHED_ON);

      expect(buttonOf(rows()[1], 'Use as default')!.disabled).toBe(false);
    });

    it('opens the window to remove a model without asking the server first', async () => {
      await framed();

      buttonOf(rows()[1], 'Delete')!.click();
      await reread();

      expect(confirm).toHaveBeenCalledWith({ at: 'home', kind: 'model-delete', ref: 'id-llama' });
    });
  });
});

describe('KcLlmModelsCardComponent with the real dialogs', () => {
  let fixture: ComponentFixture<KcLlmModelsCardComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;
  let offerAfterAiStep: ReturnType<typeof vi.fn>;
  let notifier: Required<Pick<KcNotifier, 'error' | 'success'>>;

  beforeEach(() => {
    offerAfterAiStep = vi.fn();
    notifier = { error: vi.fn(), success: vi.fn() };
  });

  const open = async (): Promise<void> => {
    TestBed.configureTestingModule({
      imports: [KcLlmModelsCardComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        LlmSettingsPageService,
        kcTestConfig({ notifier }),
        kcTestTranslation(),
        noAnimationProvider,
        { provide: KC_LLM_HOOKS, useValue: { afterAiStep: offerAfterAiStep } },
      ],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    TestBed.inject(LlmSettingsPageService).load();
    http.expectOne('/api/llm/providers').flush(PROVIDERS);
    http.expectOne('/api/llm/models').flush(MODELS);
    http.expectOne(TASKS_URL).flush([]);
    fixture = TestBed.createComponent(KcLlmModelsCardComponent);
    host = fixture.nativeElement as HTMLElement;
    await settle(fixture);
  };

  const openAddDialog = async (): Promise<void> => {
    (host.querySelector('.add-model') as HTMLButtonElement).click();
    await renderAll(fixture);
  };
  const sendAdd = async (): Promise<void> => {
    await openAddDialog();
    typeInto(inModal<HTMLInputElement>('#kc-model-add-api-id'), 'deepseek-reasoner');
    typeInto(inModal<HTMLInputElement>('#kc-model-add-name'), 'Reasoner');
    await renderAll(fixture);
    inModal<HTMLButtonElement>('#kc-model-add-submit').click();
    await renderAll(fixture);
  };
  const openDelete = async (): Promise<void> => {
    (host.querySelectorAll('li.model-row')[1].querySelector('button.delete-button') as HTMLButtonElement).click();
    await renderAll(fixture);
  };

  afterEach(() => {
    try {
      TestBed.inject(NgbModal).dismissAll();
      http.verify({ ignoreCancelled: true });
    } finally {
      TestBed.resetTestingModule();
    }
  });

  describe('the add dialog', () => {
    it('is named by its title', async () => {
      await open();
      await openAddDialog();

      expect(modalAccessibleName()).toBe('Add model');
    });

    it('closes with Esc while nothing runs', async () => {
      await open();
      await openAddDialog();

      await pressEscapeInModal(fixture);

      expect(modalIsOpen()).toBe(false);
    });

    it('does not close with Esc while the save runs, and cancel is off', async () => {
      await open();
      await sendAdd();
      const request = http.expectOne({ method: 'POST', url: '/api/llm/models' });

      await pressEscapeInModal(fixture);

      expect(modalIsOpen()).toBe(true);
      expect(inModal<HTMLButtonElement>('#kc-model-add-cancel').disabled).toBe(true);
      request.flush(null, NO_CONTENT);
      http.match('/api/llm/models').forEach((entry) => entry.flush(MODELS));
      http.match(TASKS_URL).forEach((entry) => entry.flush([]));
      await renderAll(fixture);
      expect(modalIsOpen()).toBe(false);
    });

    it('closes when the page ends, also while the save runs', async () => {
      await open();
      await sendAdd();

      fixture.destroy();
      await renderAll(fixture);

      expect(modalIsOpen()).toBe(false);
    });

  });

  describe('the result dialog of the model update', () => {
    const ANSWER = {
      syncedAt: '2026-11-29T10:00:00Z',
      providers: [{ providerId: 'deepseek', newModelsCount: 2, failedModelsCount: 1, deactivatedModelsCount: 0, skipped: null, listIncomplete: false }],
    };
    const SYNC_LOG = '/api/llm/models/sync-log?limit=20';
    const runSync = async (answer: object = ANSWER): Promise<void> => {
      (host.querySelector('button.sync-models') as HTMLButtonElement).click();
      await renderAll(fixture);
      http.expectOne({ method: 'POST', url: '/api/llm/models/sync' }).flush(answer);
      http.match('/api/llm/models').forEach((request) => request.flush(MODELS));
      http.match(TASKS_URL).forEach((request) => request.flush([]));
      http.match(SYNC_LOG).forEach((request) => request.flush([]));
      await renderAll(fixture);
    };

    it('opens after the answer, is named by its title and shows the counts apart', async () => {
      await open();
      await runSync();

      expect(modalIsOpen()).toBe(true);
      expect(modalAccessibleName()).toBe('Result of the model update');
      expect(textOf(inModal('#kc-model-sync-summary'))).toBe('New models switched on: 2. New but switched off: 1. Switched off: 0.');
      expect(textOf(inModal('#kc-model-sync-providers'))).toContain('DeepSeek');
    });

    it('closes with Esc and with its close command, and the focus goes back to the update command', async () => {
      await open();
      await runSync();
      await pressEscapeInModal(fixture);
      expect(modalIsOpen()).toBe(false);
      expect(document.activeElement).toBe(host.querySelector('button.sync-models'));

      await runSync();
      inModal<HTMLButtonElement>('#kc-model-sync-close').click();
      await renderAll(fixture);

      expect(modalIsOpen()).toBe(false);
      expect(document.activeElement).toBe(host.querySelector('button.sync-models'));
    });

    it('closes when the page ends', async () => {
      await open();
      await runSync();

      fixture.destroy();
      await renderAll(fixture);

      expect(modalIsOpen()).toBe(false);
    });

    it('opens no dialog when the page ends while the request runs, and shows no notice', async () => {
      await open();
      (host.querySelector('button.sync-models') as HTMLButtonElement).click();
      await renderAll(fixture);
      const request = http.expectOne({ method: 'POST', url: '/api/llm/models/sync' });

      fixture.destroy();
      await renderAll(fixture);

      expect(request.cancelled).toBe(true);
      expect(modalIsOpen()).toBe(false);
      expect(notifier.success).not.toHaveBeenCalled();
      expect(notifier.error).not.toHaveBeenCalled();
    });
  });

  describe('the delete question', () => {
    it('is named by its title, closes with Esc and closes when the page ends', async () => {
      await open();
      await openDelete();
      expect(modalAccessibleName()).toBe('Remove the model?');

      await pressEscapeInModal(fixture);
      expect(modalIsOpen()).toBe(false);

      await openDelete();
      fixture.destroy();
      await renderAll(fixture);
      expect(modalIsOpen()).toBe(false);
    });
  });

  describe('typed input of the add dialog', () => {
    it('stays on Esc and a click on the backdrop', async () => {
      await open();
      (host.querySelector('button.add-model') as HTMLButtonElement).click();
      await renderAll(fixture);
      typeInto(inModal<HTMLInputElement>('#kc-model-add-api-id'), 'meta/llama-4');
      await renderAll(fixture);

      await pressEscapeInModal(fixture);
      inModal('ngb-modal-window').click();
      await new Promise((resolve) => setTimeout(resolve, 400));
      await renderAll(fixture);

      expect(modalIsOpen()).toBe(true);
      TestBed.inject(NgbModal).dismissAll();
    });
  });
});
