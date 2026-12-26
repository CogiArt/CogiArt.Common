// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting, TestRequest } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { NgbActiveModal } from '@ng-bootstrap/ng-bootstrap';
import { KcNotifier } from '../../../core';
import { settle, textOf, typeInto } from '../../../testing/dom.testing';
import { kcTestConfig } from '../../../testing/kc-test-config.testing';
import { kcTestTranslation, useEnglish } from '../../../testing/kc-translation.testing';
import { providerOf } from '../../../testing/llm-settings.testing';
import { LlmSettingsPageService } from '../../page/llm-settings-page.service';
import { LlmProvider } from '../../shared/llm-provider.interface';
import { KcLlmModelAddDialogComponent } from './model-add-dialog.component';
import { KcUnsavedInputService } from '../../../core';

const NO_CONTENT = { status: 204, statusText: 'No Content' };
const PROVIDERS = [providerOf(), providerOf({ providerId: 'ollama', providerName: 'Ollama (local)' })];

describe('KcLlmModelAddDialogComponent', () => {
  let fixture: ComponentFixture<KcLlmModelAddDialogComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;
  let activeModal: { close: ReturnType<typeof vi.fn>; dismiss: ReturnType<typeof vi.fn> };
  let notifier: Required<Pick<KcNotifier, 'error' | 'success'>>;

  const open = async (providers: readonly LlmProvider[] = PROVIDERS): Promise<void> => {
    activeModal = { close: vi.fn(), dismiss: vi.fn() };
    notifier = { error: vi.fn(), success: vi.fn() };
    TestBed.configureTestingModule({
      imports: [KcLlmModelAddDialogComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        LlmSettingsPageService,
        { provide: NgbActiveModal, useValue: activeModal },
        kcTestConfig({ notifier }),
        kcTestTranslation(),
      ],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    TestBed.inject(LlmSettingsPageService).load();
    http.expectOne('/api/llm/providers').flush(providers);
    http.expectOne('/api/llm/models').flush([]);
    http.expectOne('/api/llm/tasks').flush([]);
    fixture = TestBed.createComponent(KcLlmModelAddDialogComponent);
    host = fixture.nativeElement as HTMLElement;
    await settle(fixture);
  };

  const field = <T extends HTMLElement>(id: string): T => host.querySelector(`#${id}`) as T;
  const apiId = (): HTMLInputElement => field<HTMLInputElement>('kc-model-add-api-id');
  const name = (): HTMLInputElement => field<HTMLInputElement>('kc-model-add-name');
  const modelId = (): HTMLInputElement => field<HTMLInputElement>('kc-model-add-id');
  const provider = (): HTMLSelectElement => field<HTMLSelectElement>('kc-model-add-provider');
  const alertText = (): string => textOf(host.querySelector('[role="alert"]'));
  const submit = async (): Promise<void> => {
    field<HTMLButtonElement>('kc-model-add-submit').click();
    await settle(fixture);
  };
  const addRequest = (): TestRequest => http.expectOne({ method: 'POST', url: '/api/llm/models' });
  const fillIn = async (): Promise<void> => {
    typeInto(apiId(), 'deepseek-chat');
    typeInto(name(), 'DeepSeek Chat');
    await settle(fixture);
  };

  afterEach(() => http.verify());

  describe('the form', () => {
    it('offers every provider and selects the first', async () => {
      await open();

      expect(Array.from(provider().options).map((option) => option.textContent?.trim())).toEqual(['DeepSeek', 'Ollama (local)']);
      expect(provider().value).toBe('deepseek');
    });

    it('explains the two names of a model in plain words, including the slash rule', async () => {
      await open();

      expect(textOf(host.querySelector('#kc-model-add-fields-explained-toggle'))).toBe('The two model names');
      const explanation = textOf(host.querySelector('#kc-model-add-fields-explained'));
      expect(explanation).toContain('A model has two names');
      expect(explanation).toContain('the exact model name the provider asks for');
      expect(explanation).toContain('meta/llama-3');
      expect(explanation).toContain('must not contain a "/"');
    });

    it('limits the lengths like the API', async () => {
      await open();

      expect(apiId().getAttribute('maxlength')).toBe('100');
      expect(modelId().getAttribute('maxlength')).toBe('100');
      expect(name().getAttribute('maxlength')).toBe('200');
    });

    it('proposes the id in the app from the model name at the provider', async () => {
      await open();

      typeInto(apiId(), 'deepseek-chat');
      await settle(fixture);

      expect(modelId().value).toBe('deepseek-chat');
    });

    it('replaces a slash in the proposal, because an id with a slash would be refused', async () => {
      await open();

      typeInto(apiId(), 'meta/llama-3');
      await settle(fixture);

      expect(modelId().value).toBe('meta-llama-3');
    });

    it('stops following the model name once the id was typed by hand', async () => {
      await open();
      typeInto(apiId(), 'one');
      typeInto(modelId(), 'my-id');
      typeInto(apiId(), 'two');
      await settle(fixture);

      expect(modelId().value).toBe('my-id');
    });

    it('cannot be saved without a provider and says why', async () => {
      await open([]);

      expect(field<HTMLButtonElement>('kc-model-add-submit').disabled).toBe(true);
      expect(textOf(host)).toContain('Without a provider no model can be added');
    });
  });

  describe('checks before sending', () => {
    it('refuses empty fields and sends nothing', async () => {
      await open();

      await submit();

      http.expectNone('/api/llm/models');
      expect(alertText()).toBe('Fill in all fields.');
    });

    it('refuses blank entries', async () => {
      await open();
      typeInto(apiId(), 'deepseek-chat');
      typeInto(name(), '   ');
      await settle(fixture);

      await submit();

      http.expectNone('/api/llm/models');
      expect(alertText()).toBe('Fill in all fields.');
    });

    it('refuses an id with a slash and names the rule', async () => {
      await open();
      await fillIn();
      typeInto(modelId(), 'meta/llama-3');
      await settle(fixture);

      await submit();

      http.expectNone('/api/llm/models');
      expect(alertText()).toContain('must not contain a "/"');
    });

    it('refuses an id that consists only of dots', async () => {
      await open();
      await fillIn();
      typeInto(modelId(), '..');
      await settle(fixture);

      await submit();

      http.expectNone('/api/llm/models');
      expect(alertText()).toContain('only of dots');
    });
  });

  describe('saving', () => {
    it('sends the trimmed entries, confirms with common.saved and closes', async () => {
      await open();
      typeInto(provider(), 'ollama');
      typeInto(apiId(), ' meta/llama-3 ');
      typeInto(name(), ' Llama 3 ');
      await settle(fixture);

      await submit();
      const request = addRequest();
      expect(request.request.body).toEqual({
        modelId: 'meta-llama-3',
        modelName: 'Llama 3',
        apiModelId: 'meta/llama-3',
        providerId: 'ollama',
      });
      request.flush(null, NO_CONTENT);
      http.expectOne('/api/llm/models').flush([]);
      http.expectOne('/api/llm/tasks').flush([]);
      await settle(fixture);

      expect(activeModal.close).toHaveBeenCalledTimes(1);
      expect(notifier.success).toHaveBeenCalledExactlyOnceWith('common.saved');
    });

    it('sends only one request when the button is pressed twice', async () => {
      await open();
      await fillIn();

      await submit();
      await submit();

      const requests = http.match({ method: 'POST', url: '/api/llm/models' });
      expect(requests.length).toBe(1);
      requests[0].flush(null, NO_CONTENT);
      http.expectOne('/api/llm/models').flush([]);
      http.expectOne('/api/llm/tasks').flush([]);
    });

    it.each([
      [409, 'A model with this id already exists'],
      [400, 'must not contain a "/"'],
      [404, 'does not know this provider'],
    ])('explains status %i inside the dialog and keeps it open', async (status, expected) => {
      await open();
      await fillIn();

      await submit();
      addRequest().flush(null, { status, statusText: 'x' });
      await settle(fixture);

      expect(alertText()).toContain(expected);
      expect(activeModal.close).not.toHaveBeenCalled();
      http.match('/api/llm/models').forEach((request) => request.flush([]));
      http.match('/api/llm/tasks').forEach((request) => request.flush([]));
    });
  });

  it('dismisses on cancel without a request', async () => {
    await open();

    field<HTMLButtonElement>('kc-model-add-cancel').click();

    expect(activeModal.dismiss).toHaveBeenCalledTimes(1);
    http.expectNone('/api/llm/models');
  });


  describe('unsaved input', () => {
    const unsaved = (): boolean => TestBed.inject(KcUnsavedInputService).hasUnsavedInput();

    it('reports typed entries, not the untouched dialog', async () => {
      await open();
      expect(unsaved()).toBe(false);

      typeInto(name(), 'DeepSeek Chat');
      expect(unsaved()).toBe(true);
    });
  });
});
