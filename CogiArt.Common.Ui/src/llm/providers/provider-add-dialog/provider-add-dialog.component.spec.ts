// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting, TestRequest } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { NgbActiveModal } from '@ng-bootstrap/ng-bootstrap';
import { LlmSettingsPageService } from '../../page/llm-settings-page.service';
import { settle, textOf, typeInto } from '../../../testing/dom.testing';
import { kcTestTranslation, useEnglish } from '../../../testing/kc-translation.testing';
import { expectPasswordManagerOptOut, expectUsernameHint } from '../username-hint.testing';
import { Mock } from 'vitest';
import { kcTestConfig } from '../../../testing/kc-test-config.testing';
import { KcLlmProviderAddDialogComponent } from './provider-add-dialog.component';
import { FRESH_SIGN_IN_HEADER, FRESH_SIGN_IN_REQUIRED } from '../../../auth/shared/auth-routes.constants';
import { KcSessionEndService, KcUnsavedInputService } from '../../../core';

const SECRET_KEY = 'sk-secret-value-12345';
const NO_CONTENT = { status: 204, statusText: 'No Content' };
const PROVIDERS_URL = '/api/llm/providers';

describe('KcLlmProviderAddDialogComponent', () => {
  const notifier: { error: Mock<(textKey: string) => void>; success: Mock<(textKey: string) => void> } = {
    error: vi.fn<(textKey: string) => void>(),
    success: vi.fn<(textKey: string) => void>(),
  };
  const toastTexts = (): string[] => notifier.success.mock.calls.map(([key]) => key);

  beforeEach(() => {
    notifier.error.mockClear();
    notifier.success.mockClear();
  });

  let fixture: ComponentFixture<KcLlmProviderAddDialogComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;
  let activeModal: { close: ReturnType<typeof vi.fn>; dismiss: ReturnType<typeof vi.fn> };
  let busyWhenLeaving: boolean | null;

  const open = async (): Promise<void> => {
    busyWhenLeaving = null;
    const leave = (): void => {
      busyWhenLeaving = fixture.componentInstance.busy();
    };
    activeModal = { close: vi.fn(leave), dismiss: vi.fn(leave) };
    TestBed.configureTestingModule({
      imports: [KcLlmProviderAddDialogComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        LlmSettingsPageService,
        { provide: NgbActiveModal, useValue: activeModal },
        kcTestTranslation(),
        kcTestConfig({ notifier }),
      ],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(KcLlmProviderAddDialogComponent);
    host = fixture.nativeElement as HTMLElement;
    await settle(fixture);
  };

  const field = <T extends HTMLElement>(id: string): T => host.querySelector(`#${id}`) as T;
  const idField = (): HTMLInputElement => field<HTMLInputElement>('kc-provider-add-id');
  const nameField = (): HTMLInputElement => field<HTMLInputElement>('kc-provider-add-name');
  const addressField = (): HTMLInputElement => field<HTMLInputElement>('kc-provider-add-address');
  const versionField = (): HTMLInputElement => field<HTMLInputElement>('kc-provider-add-api-version');
  const priorityField = (): HTMLInputElement => field<HTMLInputElement>('kc-provider-add-priority');
  const requiresKeyField = (): HTMLInputElement => field<HTMLInputElement>('kc-provider-add-requires-key');
  const keyField = (): HTMLInputElement => field<HTMLInputElement>('kc-provider-add-key');
  const enabledField = (): HTMLInputElement => field<HTMLInputElement>('kc-provider-add-enabled');
  const fillRequired = async (): Promise<void> => {
    typeInto(idField(), 'my-ai');
    typeInto(nameField(), 'My AI');
    await settle(fixture);
  };
  const submit = async (): Promise<void> => {
    field<HTMLButtonElement>('kc-provider-add-submit').click();
    await settle(fixture);
  };
  const createRequest = (): TestRequest => http.expectOne({ method: 'POST', url: PROVIDERS_URL });
  const flushReloads = (): void => {
    http.match(PROVIDERS_URL).forEach((request) => request.flush([]));
    http.match('/api/llm/models').forEach((request) => request.flush([]));
    http.match('/api/llm/tasks').forEach((request) => request.flush([]));
  };
  const alertText = (): string => textOf(host.querySelector('[role="alert"]'));

  afterEach(() => http.verify());

  describe('opening', () => {
    it('has a title and empty fields, priority 10, "needs a key" checked and the provider switched off', async () => {
      await open();

      expect(textOf(host.querySelector('.modal-title'))).toBe('Add provider');
      expect(idField().value).toBe('');
      expect(nameField().value).toBe('');
      expect(addressField().value).toBe('');
      expect(versionField().value).toBe('');
      expect(priorityField().value).toBe('10');
      expect(requiresKeyField().checked).toBe(true);
      expect(enabledField().checked).toBe(false);
      expect(textOf(host)).toContain('A provider that needs a key is switched off until one is entered');
    });

    it('limits the entries to the lengths of the API', async () => {
      await open();

      expect(idField().getAttribute('maxlength')).toBe('50');
      expect(nameField().getAttribute('maxlength')).toBe('100');
      expect(addressField().getAttribute('maxlength')).toBe('500');
      expect(versionField().getAttribute('maxlength')).toBe('50');
      expect(keyField().getAttribute('maxlength')).toBe('800');
      expect(priorityField().getAttribute('min')).toBe('1');
      expect(priorityField().getAttribute('max')).toBe('100');
    });

    it('makes the key field a password field with new-password, the opt-out attributes and a hidden identity of its own', async () => {
      await open();

      expect(keyField().type).toBe('password');
      expect(keyField().getAttribute('autocomplete')).toBe('new-password');
      expect(keyField().getAttribute('name')).toBe('api-key');
      expectPasswordManagerOptOut(host, true);
      expectUsernameHint(host, 'api-key:');

      typeInto(idField(), ' my-ai ');
      await settle(fixture);
      expectUsernameHint(host, 'api-key:my-ai');
    });

    it('says that the key is stored on the server, encrypted, and never shown again', async () => {
      await open();

      expect(textOf(host.querySelector('#kc-provider-add-key-hint'))).toBe(
        'TestApp stores the key encrypted on the server and never shows it again. Leave empty to enter it later.',
      );
    });

    it('has no key field while "needs a key" is off, and the typed key is gone', async () => {
      await open();
      typeInto(keyField(), SECRET_KEY);
      await settle(fixture);

      requiresKeyField().click();
      await settle(fixture);

      expect(keyField()).toBeNull();
      expect(host.querySelector('input[type="password"]')).toBeNull();
      expect(host.querySelector('input[autocomplete="username"]')).toBeNull();
      expect(fixture.componentInstance.apiKey()).toBe('');
    });
  });

  describe('hints', () => {
    it('says that the name must not be empty and ties the hint to the name field', async () => {
      await open();

      expect(textOf(host.querySelector('#kc-provider-add-name-hint'))).toBe('The name must not be empty.');
      const describedBy = host.querySelector('#kc-provider-add-name')?.getAttribute('aria-describedby');
      expect(describedBy).toBe('kc-provider-add-name-hint kc-provider-add-error');
    });

    it('says that the smaller priority comes first, in the list and when the models are updated, and promises no fallback', async () => {
      await open();

      const hint = textOf(host.querySelector('#kc-provider-add-priority-hint'));
      expect(hint).toBe(
        'Whole number from 1 to 100. The smaller number comes first: in the list of providers and when the models are updated.',
      );
      expect(hint.toLowerCase()).not.toContain('fall');
    });

    it('with the app switch sends a keyed provider over plain http to another computer and describes that rule', async () => {
      await open();
      TestBed.inject(LlmSettingsPageService).loadAdministration();
      http.expectOne('/api/llm/administration').flush({ providerSettingsLocked: false, allowKeyOverPlainHttp: true });
      await fillRequired();
      typeInto(addressField(), 'http://ai.example.org:8080/v1/');
      await settle(fixture);

      expect(textOf(host.querySelector('#kc-provider-add-address-hint'))).toContain(
        'http:// to another computer is allowed here also with a key',
      );
      await submit();
      const request = createRequest();
      expect(request.request.body).toMatchObject({ baseUrl: 'http://ai.example.org:8080/v1/', requiresApiKey: true });
      request.flush(null, NO_CONTENT);
      flushReloads();
    });

    it('describes the address rule: https, http to this computer, or http to another computer for a provider that needs no key', async () => {
      await open();

      expect(textOf(host.querySelector('#kc-provider-add-address-hint'))).toContain(
        'http:// works only for a provider on the computer running TestApp, for example http://localhost:11434/v1/, or for a provider that needs no key',
      );
    });
  });

  describe('checks before sending', () => {
    it('asks for an id and sends nothing', async () => {
      await open();
      typeInto(nameField(), 'My AI');
      await settle(fixture);

      await submit();

      http.expectNone(PROVIDERS_URL);
      expect(alertText()).toBe('Enter the ID of the provider.');
    });

    it.each(['my ai', 'my/ai', 'my.ai'])('refuses the id "%s" and sends nothing', async (id) => {
      await open();
      await fillRequired();
      typeInto(idField(), id);
      await settle(fixture);

      await submit();

      http.expectNone(PROVIDERS_URL);
      expect(alertText()).toBe('The ID may contain only letters, digits, - and _.');
    });

    it('asks for a name', async () => {
      await open();
      typeInto(idField(), 'my-ai');
      await settle(fixture);

      await submit();

      http.expectNone(PROVIDERS_URL);
      expect(alertText()).toBe('Enter the name of the provider.');
    });

    it.each(['0', '101', '', '2.5', 'abc'])('refuses the priority "%s" and names the range', async (priority) => {
      await open();
      await fillRequired();
      typeInto(priorityField(), priority);
      await settle(fixture);

      await submit();

      http.expectNone(PROVIDERS_URL);
      expect(alertText()).toBe('The priority must be a whole number from 1 to 100.');
    });

    it('refuses an address that is no web address', async () => {
      await open();
      await fillRequired();
      typeInto(addressField(), 'api.example.org');
      await settle(fixture);

      await submit();

      http.expectNone(PROVIDERS_URL);
      expect(alertText()).toContain('complete web address');
    });

    it.each(['http://api.example.org/v1/', 'https://user:secret@api.example.org/v1/', 'https://api.example.org/v1/#x'])(
      'refuses the address %s because the API would refuse it',
      async (address) => {
        await open();
        await fillRequired();
        typeInto(addressField(), address);
        await settle(fixture);

        await submit();

        http.expectNone(PROVIDERS_URL);
        expect(alertText()).toContain('must start with https://');
      },
    );

    it('refuses an address with a query', async () => {
      await open();
      await fillRequired();
      typeInto(addressField(), 'https://api.example.org/v1/?key=1');
      await settle(fixture);

      await submit();

      http.expectNone(PROVIDERS_URL);
      expect(alertText()).toContain('must start with https://');
    });

    it('refuses an address of 500 characters without a trailing slash, because the server adds one', async () => {
      await open();
      await fillRequired();
      typeInto(addressField(), `https://a.example.org/${'p'.repeat(500 - 'https://a.example.org/'.length)}`);
      await settle(fixture);

      await submit();

      http.expectNone(PROVIDERS_URL);
      expect(alertText()).toBe('An entry is longer than allowed.');
    });

    it('refuses an API version with characters the API does not take', async () => {
      await open();
      await fillRequired();
      typeInto(versionField(), 'v 1');
      await settle(fixture);

      await submit();

      http.expectNone(PROVIDERS_URL);
      expect(alertText()).toContain('The API version may contain only letters');
    });

    it('keeps the typed key when the entries are refused before sending (nothing was sent)', async () => {
      await open();
      typeInto(keyField(), SECRET_KEY);
      await settle(fixture);

      await submit();

      http.expectNone(PROVIDERS_URL);
      expect(fixture.componentInstance.apiKey()).toBe(SECRET_KEY);
      expect(alertText()).not.toContain('key field is empty');
    });
  });

  describe('a provider without a key', () => {
    it.each(['http://localhost:11434/v1/', 'http://127.0.0.1:8080/v1/', 'http://192.168.0.5:11434/v1/', 'https://10.1.2.3/v1/', 'http://[fd12::5]:8080/v1/'])(
      'is added in one step for the local address %s: no key asked, switched on, models fetched',
      async (address) => {
        await open();
        await fillRequired();
        typeInto(addressField(), address);
        await settle(fixture);

        expect(requiresKeyField().checked).toBe(false);
        expect(keyField()).toBeNull();
        expect(enabledField().checked).toBe(true);
        await submit();
        const request = createRequest();
        expect(request.request.body).toMatchObject({ requiresApiKey: false, isEnabled: true });
        expect(request.request.body).not.toHaveProperty('apiKey');
        request.flush(null, NO_CONTENT);
        flushReloads();
        await settle(fixture);

        expect(activeModal.close).toHaveBeenCalledWith({ keySavedFor: 'my-ai' });
      },
    );

    it('keeps asking for a key at a public address', async () => {
      await open();
      typeInto(addressField(), 'https://172.32.0.1/v1/');
      await settle(fixture);

      expect(requiresKeyField().checked).toBe(true);
      expect(enabledField().checked).toBe(false);
    });

    it('asks for a key again when the owner ticks the box for a local address, also after a refusal of the server', async () => {
      await open();
      await fillRequired();
      typeInto(addressField(), 'http://localhost:11434/v1/');
      await settle(fixture);
      requiresKeyField().click();
      await settle(fixture);
      typeInto(keyField(), SECRET_KEY);
      await settle(fixture);

      await submit();
      createRequest().flush(null, { status: 409, statusText: 'Conflict' });
      await settle(fixture);

      expect(requiresKeyField().checked).toBe(true);
      expect(keyField()).not.toBeNull();
      flushReloads();
    });

    it('keeps a typed key when the address turns out to be local', async () => {
      await open();
      typeInto(keyField(), SECRET_KEY);
      typeInto(addressField(), 'http://localhost:11434/v1/');
      await settle(fixture);

      expect(requiresKeyField().checked).toBe(true);
      expect(fixture.componentInstance.apiKey()).toBe(SECRET_KEY);
    });

    it('can still be added switched off', async () => {
      await open();
      await fillRequired();
      typeInto(addressField(), 'http://localhost:11434/v1/');
      await settle(fixture);
      enabledField().click();
      await settle(fixture);

      await submit();
      const request = createRequest();
      expect(request.request.body).toMatchObject({ isEnabled: false });
      request.flush(null, NO_CONTENT);
      flushReloads();
      await settle(fixture);

      expect(activeModal.close).toHaveBeenCalledWith({ keySavedFor: null });
    });
  });

  describe('saving', () => {
    it('sends only the required entries when nothing optional was entered, shows a toast and closes', async () => {
      await open();
      await fillRequired();

      await submit();
      const request = createRequest();
      expect(request.request.body).toEqual({
        providerId: 'my-ai',
        providerName: 'My AI',
        requiresApiKey: true,
        isEnabled: false,
        priority: 10,
      });
      request.flush(null, NO_CONTENT);
      flushReloads();
      await settle(fixture);

      expect(activeModal.close).toHaveBeenCalledTimes(1);
      expect(toastTexts()).toEqual(['common.saved']);
    });

    it('sends all entries, the key trimmed and the enabled switch as set', async () => {
      await open();
      typeInto(idField(), ' My_AI-2 ');
      typeInto(nameField(), ' My AI ');
      typeInto(addressField(), ' https://api.example.org/v1/ ');
      typeInto(versionField(), ' 2024-06-01 ');
      typeInto(priorityField(), '25');
      typeInto(keyField(), ` ${SECRET_KEY} `);
      enabledField().click();
      await settle(fixture);

      await submit();
      const request = createRequest();
      expect(request.request.body).toEqual({
        providerId: 'My_AI-2',
        providerName: 'My AI',
        apiKey: SECRET_KEY,
        requiresApiKey: true,
        baseUrl: 'https://api.example.org/v1/',
        apiVersion: '2024-06-01',
        isEnabled: true,
        priority: 25,
      });
      expect(JSON.stringify(request.request.body)).not.toContain('api-key:');
      request.flush(null, NO_CONTENT);
      flushReloads();
    });

    it('sends http to this computer', async () => {
      await open();
      await fillRequired();
      typeInto(addressField(), 'http://localhost:11434/v1/');
      await settle(fixture);

      await submit();
      const request = createRequest();
      expect((request.request.body as { baseUrl: string }).baseUrl).toBe('http://localhost:11434/v1/');
      request.flush(null, NO_CONTENT);
      flushReloads();
    });

    it('sends http to another computer only for a provider that needs no key', async () => {
      await open();
      await fillRequired();
      typeInto(addressField(), 'http://ai.example.org:11434/v1/');
      await settle(fixture);

      await submit();
      http.expectNone(PROVIDERS_URL);
      expect(alertText()).toContain('must start with https://');

      requiresKeyField().click();
      await settle(fixture);
      await submit();
      const request = createRequest();
      expect(request.request.body).toMatchObject({ baseUrl: 'http://ai.example.org:11434/v1/', requiresApiKey: false, isEnabled: true });
      request.flush(null, NO_CONTENT);
      flushReloads();
    });

    it('sends no key for a provider that needs none, even when one was typed before', async () => {
      await open();
      await fillRequired();
      typeInto(keyField(), SECRET_KEY);
      requiresKeyField().click();
      await settle(fixture);

      await submit();
      const request = createRequest();
      expect(request.request.body).toEqual({
        providerId: 'my-ai',
        providerName: 'My AI',
        requiresApiKey: false,
        isEnabled: true,
        priority: 10,
      });
      request.flush(null, NO_CONTENT);
      flushReloads();
    });

    it('empties the key field and the model before the request, and after the save', async () => {
      await open();
      await fillRequired();
      typeInto(keyField(), SECRET_KEY);
      await settle(fixture);
      expect(fixture.componentInstance.apiKey()).toBe(SECRET_KEY);

      await submit();
      expect(fixture.componentInstance.apiKey()).toBe('');
      expect(keyField().value).toBe('');
      const request = createRequest();
      expect((request.request.body as { apiKey: string }).apiKey).toBe(SECRET_KEY);
      request.flush(null, NO_CONTENT);
      flushReloads();
      await settle(fixture);

      expect(fixture.componentInstance.apiKey()).toBe('');
      expect(textOf(host)).not.toContain(SECRET_KEY);
    });

    it.each([
      ['ProviderId', 'The ID may contain only letters, digits, - and _.'],
      ['ProviderName', 'Enter the name of the provider.'],
      ['BaseUrl', 'The address must start with https://'],
      ['ApiVersion', 'The API version may contain only letters'],
      ['Priority', 'The priority must be a whole number from 1 to 100.'],
      ['ApiKey', 'An entry is longer than allowed.'],
    ])('names the field %s that the API refuses (400), by its key only', async (field400, expected) => {
      await open();
      await fillRequired();

      await submit();
      createRequest().flush(
        { title: 'x', status: 400, errors: { [field400]: ['Server text that must not be shown'] } },
        { status: 400, statusText: 'Bad Request' },
      );
      await settle(fixture);

      expect(alertText()).toContain(expected);
      expect(alertText()).not.toContain('Server text');
      flushReloads();
    });

    it('keeps the general text for a 400 that names no known field', async () => {
      await open();
      await fillRequired();

      await submit();
      createRequest().flush({ title: 'x', status: 400 }, { status: 400, statusText: 'Bad Request' });
      await settle(fixture);

      expect(alertText()).toContain('TestApp does not accept these details. Check the ID');
      flushReloads();
    });

    it('sends only one request when the button is pressed twice', async () => {
      await open();
      await fillRequired();

      await submit();
      await submit();

      const requests = http.match({ method: 'POST', url: PROVIDERS_URL });
      expect(requests.length).toBe(1);
      expect(field<HTMLButtonElement>('kc-provider-add-submit').disabled).toBe(true);
      requests[0].flush(null, NO_CONTENT);
      flushReloads();
    });
  });

  describe('a refusal of the API', () => {
    const refuse = async (status: number, withKey = false): Promise<void> => {
      await open();
      await fillRequired();
      if (withKey) {
        typeInto(keyField(), SECRET_KEY);
        await settle(fixture);
      }
      await submit();
      const request = createRequest();
      if (status === 0) {
        request.error(new ProgressEvent('error'));
      } else {
        request.flush(null, { status, statusText: 'x' });
      }
      await settle(fixture);
    };

    it('says that the id exists on a 409, keeps the dialog open and reloads the lists', async () => {
      await refuse(409);

      expect(alertText()).toBe('A provider with this ID already exists. Choose another ID.');
      expect(activeModal.close).not.toHaveBeenCalled();
      expect(toastTexts()).toEqual([]);
      flushReloads();
    });

    it('asks to check the entries on a 400', async () => {
      await refuse(400);

      expect(alertText()).toContain('Check the ID, the address');
      expect(activeModal.close).not.toHaveBeenCalled();
    });

    it('says that TestApp does not answer when the API is unreachable (0)', async () => {
      await refuse(0);

      expect(alertText()).toContain('TestApp does not answer');
    });

    it('gives the generic text for any other status', async () => {
      await refuse(500);

      expect(alertText()).toBe('That did not work. Please try again.');
    });

    it('keeps the entries, empties the key field, names that and keeps no key anywhere', async () => {
      await refuse(400, true);

      expect(idField().value).toBe('my-ai');
      expect(keyField().value).toBe('');
      expect(fixture.componentInstance.apiKey()).toBe('');
      expect(alertText()).toContain('the key field is empty now');
      expect(textOf(host)).not.toContain(SECRET_KEY);
    });

    it('does not say that the key field was emptied when no key was typed', async () => {
      await refuse(400);

      expect(alertText()).not.toContain('the key field is empty now');
    });

    it('allows sending again after a refusal', async () => {
      await refuse(409);
      flushReloads();
      typeInto(idField(), 'my-ai-2');
      await settle(fixture);

      await submit();

      expect(createRequest().request.body).toMatchObject({ providerId: 'my-ai-2' });
      flushReloads();
    });
  });

  describe('cancelling and leaving', () => {
    it('empties the key and dismisses the dialog on cancel', async () => {
      await open();
      typeInto(keyField(), SECRET_KEY);
      await settle(fixture);

      field<HTMLButtonElement>('kc-provider-add-cancel').click();
      await settle(fixture);

      expect(fixture.componentInstance.apiKey()).toBe('');
      expect(keyField().value).toBe('');
      expect(activeModal.dismiss).toHaveBeenCalledTimes(1);
      http.expectNone(PROVIDERS_URL);
    });

    it('cannot be cancelled while the save runs', async () => {
      await open();
      await fillRequired();
      await submit();

      expect(field<HTMLButtonElement>('kc-provider-add-cancel').disabled).toBe(true);
      field<HTMLButtonElement>('kc-provider-add-cancel').click();
      await settle(fixture);
      expect(activeModal.dismiss).not.toHaveBeenCalled();
      createRequest().flush(null, NO_CONTENT);
      flushReloads();
    });

    it('empties the key when the dialog is destroyed, which is what Esc and a click on the backdrop do', async () => {
      await open();
      typeInto(keyField(), SECRET_KEY);
      await settle(fixture);
      expect(fixture.componentInstance.apiKey()).toBe(SECRET_KEY);

      fixture.destroy();

      expect(fixture.componentInstance.apiKey()).toBe('');
    });

    it('is no longer busy when it closes after the save, so that the page can close it', async () => {
      await open();
      await fillRequired();

      await submit();
      createRequest().flush(null, NO_CONTENT);
      flushReloads();
      await settle(fixture);

      expect(activeModal.close).toHaveBeenCalledTimes(1);
      expect(busyWhenLeaving).toBe(false);
    });

    it('closes without a text of its own when the session ended during the save (401), with no key left', async () => {
      await open();
      await fillRequired();
      typeInto(keyField(), SECRET_KEY);
      await settle(fixture);

      await submit();
      createRequest().flush(null, { status: 401, statusText: 'Unauthorized' });
      await settle(fixture);

      expect(activeModal.dismiss).toHaveBeenCalledTimes(1);
      expect(busyWhenLeaving).toBe(false);
      expect(alertText()).toBe('');
      expect(toastTexts()).toEqual([]);
      expect(fixture.componentInstance.apiKey()).toBe('');
    });

    it('shows no toast and does not close when the dialog was destroyed before the answer came', async () => {
      await open();
      await fillRequired();
      await submit();
      const request = createRequest();

      fixture.destroy();

      expect(request.cancelled).toBe(true);
      expect(activeModal.close).not.toHaveBeenCalled();
      expect(toastTexts()).toEqual([]);
    });
  });

  describe('an address on the network without encryption', () => {
    const SENTENCE = 'On your own network, but without encryption: anyone reading along on the network sees the text.';
    const sentence = (): HTMLElement => field<HTMLElement>('kc-provider-add-address-plain');
    const type = async (value: string): Promise<void> => {
      typeInto(addressField(), value);
      await settle(fixture);
    };

    it('says so under the address field for http to another computer of the network, and ties it to the field', async () => {
      await open();
      for (const address of ['http://192.168.1.20:11434/v1/', 'http://10.0.0.5/v1/', 'http://[fd12::1]:8080/v1/']) {
        await type(address);
        expect(textOf(sentence())).toBe(SENTENCE);
      }
      expect(addressField().getAttribute('aria-describedby')).toContain('kc-provider-add-address-plain');
    });

    it('says nothing for https, for this computer and without an address', async () => {
      await open();
      for (const address of ['https://192.168.1.20/v1/', 'http://localhost:11434/v1/', 'http://127.0.0.1/v1/', '']) {
        await type(address);
        expect(textOf(sentence())).toBe('');
      }
    });
  });


  describe('unsaved input', () => {
    const unsaved = (): boolean => TestBed.inject(KcUnsavedInputService).hasUnsavedInput();

    it('reports typed entries, not the untouched dialog', async () => {
      await open();
      expect(unsaved()).toBe(false);

      typeInto(nameField(), 'My AI');
      expect(unsaved()).toBe(true);
    });
  });

  describe('plain http to a computer that is not on a private network address', () => {
    const SENTENCE = 'Not encrypted: anyone reading along sees the text.';

    it.each(['http://example.org/v1', 'http://mybox.local:11434', 'http://ollama-server/v1', 'http://8.8.8.8/'])(
      'warns for %s',
      async (address) => {
        await open();

        typeInto(host.querySelector('#kc-provider-add-address') as HTMLInputElement, address);
        await settle(fixture);

        expect(textOf(host)).toContain(SENTENCE);
      },
    );

    it.each(['http://localhost:11434', 'http://127.0.0.2/', 'http://[::1]:8080/', 'https://example.org/', 'http://192.168.1.20/'])(
      'does not say it for %s',
      async (address) => {
        await open();

        typeInto(host.querySelector('#kc-provider-add-address') as HTMLInputElement, address);
        await settle(fixture);

        expect(textOf(host)).not.toContain(SENTENCE);
      },
    );
  });

  it('is not unsaved any more when only the key was typed and the person signs out', async () => {
    await open();
    typeInto(keyField(), SECRET_KEY);
    await settle(fixture);

    TestBed.inject(KcSessionEndService).leave();
    expect(TestBed.inject(KcUnsavedInputService).hasUnsavedInput()).toBe(false);
    await settle(fixture);
    expect(keyField().value).toBe('');
  });

  describe('a save that needs a fresh sign-in', () => {
    const refuse = async (): Promise<void> => {
      await fillRequired();
      typeInto(keyField(), SECRET_KEY);
      await settle(fixture);
      await submit();
      createRequest().flush({}, { status: 403, statusText: 'Forbidden', headers: { [FRESH_SIGN_IN_HEADER]: FRESH_SIGN_IN_REQUIRED } });
      http.expectOne('/api/session/second-factor').flush({ totpEnabled: false });
      await settle(fixture);
    };

    it('lets the key and the step go when the person signs out, so nothing is saved without it; the other entries stay', async () => {
      await open();
      await refuse();

      TestBed.inject(KcSessionEndService).leave();
      await settle(fixture);

      expect([keyField().value, idField().value, nameField().value]).toEqual(['', 'my-ai', 'My AI']);
      expect(field('kc-step-up-password')).toBeNull();
      expect(TestBed.inject(KcUnsavedInputService).hasUnsavedInput()).toBe(true);
    });

    it('keeps the inputs, asks for the confirmation and saves again with the same key', async () => {
      await open();
      await refuse();

      expect(keyField().value).toBe(SECRET_KEY);
      expect(idField().value).toBe('my-ai');
      typeInto(field<HTMLInputElement>('kc-step-up-password'), 'owner-password');
      await settle(fixture);
      field<HTMLButtonElement>('kc-step-up-submit').click();
      http.expectOne('/api/session/step-up').flush(null, NO_CONTENT);
      await settle(fixture);

      const repeated = createRequest();
      expect(repeated.request.body.apiKey).toBe(SECRET_KEY);
      repeated.flush(null, NO_CONTENT);
      await settle(fixture);
      flushReloads();
      expect(activeModal.close).toHaveBeenCalled();
    });

    it('forgets the kept key on cancel', async () => {
      await open();
      await refuse();

      field<HTMLButtonElement>('kc-provider-add-cancel').click();

      expect(fixture.componentInstance.apiKey()).toBe('');
    });
  });
});
