// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ApplicationRef } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { NgbConfig, NgbModal, NgbModalRef } from '@ng-bootstrap/ng-bootstrap';
import { Mock } from 'vitest';
import { KC_LLM_HOOKS } from '../../../core';
import { KcConfirmDialogComponent } from '../../../core/dialog';
import { KC_FRAME_OUTSIDE } from '../../../frame/outside/kc-frame-outside.token';
import { settle, textOf, typeInto } from '../../../testing/dom.testing';
import { kcTestConfig } from '../../../testing/kc-test-config.testing';
import { kcTestTranslation, useEnglish } from '../../../testing/kc-translation.testing';
import { modelOf, providerOf } from '../../../testing/llm-settings.testing';
import { modalAccessibleName } from '../../../testing/real-modal.testing';
import { LlmSettingsPageService } from '../../page/llm-settings-page.service';
import { LlmModel } from '../../shared/llm-model.interface';
import { LlmProvider } from '../../shared/llm-provider.interface';
import { KcLlmProviderAddDialogComponent } from '../provider-add-dialog/provider-add-dialog.component';
import { KcLlmProviderDiscoverDialogComponent } from '../provider-discover-dialog/provider-discover-dialog.component';
import { KcLlmProviderEditDialogComponent } from '../provider-edit-dialog/provider-edit-dialog.component';
import { KcLlmProvidersCardComponent } from './kc-llm-providers-card.component';

const SECRET_KEY = 'sk-secret-value-12345';
const NO_CONTENT = { status: 204, statusText: 'No Content' };

describe('KcLlmProvidersCardComponent', () => {
  const notifier: { error: Mock<(textKey: string) => void>; success: Mock<(textKey: string) => void> } = {
    error: vi.fn<(textKey: string) => void>(),
    success: vi.fn<(textKey: string) => void>(),
  };

  const toastTexts = (): string[] => notifier.success.mock.calls.map(([key]) => key);

  beforeEach(() => {
    notifier.error.mockClear();
    notifier.success.mockClear();
  });

  let fixture: ComponentFixture<KcLlmProvidersCardComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;
  let offerAfterAiStep: ReturnType<typeof vi.fn>;

  const open = async (providers: readonly LlmProvider[], models: readonly LlmModel[] = [], outside?: object): Promise<void> => {
    offerAfterAiStep = vi.fn();
    TestBed.configureTestingModule({
      imports: [KcLlmProvidersCardComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        LlmSettingsPageService,
        kcTestTranslation(),
        { provide: KC_LLM_HOOKS, useValue: { afterAiStep: offerAfterAiStep } },
        kcTestConfig({ notifier }),
        ...(outside ? [{ provide: KC_FRAME_OUTSIDE, useValue: outside }] : []),
      ],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    TestBed.inject(LlmSettingsPageService).load();
    http.expectOne('/api/llm/providers').flush(providers);
    http.expectOne('/api/llm/models').flush(models);
    http.expectOne('/api/llm/tasks').flush([]);
    fixture = TestBed.createComponent(KcLlmProvidersCardComponent);
    host = fixture.nativeElement as HTMLElement;
    await settle(fixture);
  };

  const rows = (): HTMLElement[] => Array.from(host.querySelectorAll('li.provider-row'));
  const trashOf = (row: HTMLElement): HTMLButtonElement => row.querySelector('button.delete-button') as HTMLButtonElement;
  const alertText = (): string => textOf(host.querySelector('[role="alert"]'));
  const mockModal = (result: Promise<unknown>) => {
    const configure = vi.fn();
    const modalOpen = vi
      .spyOn(TestBed.inject(NgbModal), 'open')
      .mockReturnValue({ componentInstance: { configure }, result, dismiss: vi.fn() } as unknown as NgbModalRef);
    return { modalOpen, configure };
  };
  const afterClick = async (): Promise<void> => {
    await settle(fixture);
    await Promise.resolve();
    await settle(fixture);
  };
  const flushReloads = (providers: readonly LlmProvider[], models: readonly LlmModel[]): void => {
    http.match('/api/llm/providers').forEach((request) => request.flush(providers));
    http.match('/api/llm/models').forEach((request) => request.flush(models));
    http.match('/api/llm/tasks').forEach((request) => request.flush([]));
  };
  const stateOf = (row: HTMLElement, selector: string): HTMLElement => row.querySelector(selector) as HTMLElement;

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

  it('sends nothing when the owner cancels the proof of a deletion', async () => {
    await open([providerOf({ providerId: 'other', providerName: 'Other' })]);
    mockModal(Promise.resolve(true));
    trashOf(rows()[0]).click();
    await afterClick();
    http.expectOne({ method: 'DELETE', url: '/api/llm/providers/other' }).flush(null, UNPROVEN);
    await settle(fixture);
    http.expectOne('/api/session/second-factor').flush({ totpEnabled: false });
    await settle(fixture);
    (host.querySelector('#kc-step-up-cancel') as HTMLButtonElement).click();
    await settle(fixture);

    http.expectNone('/api/llm/providers/other');
  });

  it('asks for the proof the server wants and deletes the same provider after it, without asking twice', async () => {
    const provider = providerOf({ providerId: 'other', providerName: 'Other' });
    await open([provider]);
    const { modalOpen } = mockModal(Promise.resolve(true));
    trashOf(rows()[0]).click();
    await afterClick();
    http.expectOne({ method: 'DELETE', url: '/api/llm/providers/other' }).flush(null, UNPROVEN);
    await settle(fixture);
    await prove();

    http.expectOne({ method: 'DELETE', url: '/api/llm/providers/other' }).flush(null, NO_CONTENT);
    http.expectOne('/api/llm/providers').flush([]);
    http.expectOne('/api/llm/models').flush([]);
    http.expectOne('/api/llm/tasks').flush([]);
    await settle(fixture);
    expect(modalOpen).toHaveBeenCalledTimes(1);
    expect(host.querySelector('kc-step-up-again')).toBeNull();
  });

  it('lists every provider with name, address, key state and the enabled state, as icons with a hidden text and a tooltip', async () => {
    await open([
      providerOf(),
      providerOf({ providerId: 'ollama', providerName: 'Ollama', baseUrl: 'http://localhost:11434/v1/', requiresApiKey: false, hasApiKey: false, isEnabled: false }),
    ]);

    expect(host.querySelector('h3')?.textContent?.trim()).toBe('Providers');
    expect(textOf(rows()[0].querySelector('.name'))).toBe('DeepSeek');
    expect(textOf(rows()[0].querySelector('.address'))).toBe('https://api.deepseek.com/v1/');
    expect(textOf(stateOf(rows()[0], '.key-state'))).toBe('Key: stored');
    expect(stateOf(rows()[0], '.key-state').getAttribute('title')).toBe('stored');
    expect(textOf(stateOf(rows()[0], '.enabled-state'))).toBe('Enabled: Yes');
    expect(stateOf(rows()[0], '.enabled-state').getAttribute('title')).toBe('Provider switched on');
    expect(textOf(rows()[1].querySelector('.name'))).toBe('Ollama');
    expect(textOf(rows()[1].querySelector('.address'))).toBe('http://localhost:11434/v1/');
    expect(textOf(stateOf(rows()[1], '.key-state'))).toBe('Key: not needed');
    expect(textOf(stateOf(rows()[1], '.enabled-state'))).toBe('Enabled: No');
    expect(stateOf(rows()[1], '.enabled-state').getAttribute('title')).toBe('Provider switched off');
  });

  it('draws the three key states with three different shapes, not only colours', async () => {
    await open([
      providerOf({ providerId: 'a' }),
      providerOf({ providerId: 'b', hasApiKey: false }),
      providerOf({ providerId: 'c', requiresApiKey: false, hasApiKey: false }),
    ]);

    const shapes = rows().map((row) => stateOf(row, '.key-state svg').getAttribute('data-icon'));
    expect(new Set(shapes).size).toBe(3);
  });

  it('marks a missing key as a problem, not only by colour', async () => {
    await open([providerOf({ hasApiKey: false })]);

    const key = rows()[0].querySelector('.key-state') as HTMLElement;
    expect(textOf(key)).toBe('Key: no key');
    expect(key.classList.contains('key-missing')).toBe(true);
  });

  it('says on the row that a stored key can no longer be read and opens the edit dialog of that provider from the note', async () => {
    await open([providerOf(), providerOf({ providerId: 'openai', providerName: 'OpenAI', keyUnreadable: true })]);
    const { modalOpen, configure } = mockModal(Promise.resolve(true));

    const key = stateOf(rows()[1], '.key-state');
    expect(key.classList.contains('key-unreadable')).toBe(true);
    expect(textOf(key)).toBe('Key: Key cannot be read – please enter it again');
    expect(key.getAttribute('title')).toBe('Key cannot be read – please enter it again');
    expect(stateOf(rows()[1], '.key-state svg').getAttribute('data-icon')).not.toBe(stateOf(rows()[0], '.key-state svg').getAttribute('data-icon'));
    expect(rows()[0].querySelector('.key-unreadable-action')).toBeNull();
    const action = rows()[1].querySelector('button.key-unreadable-action') as HTMLButtonElement;
    expect(textOf(action)).toBe('Key cannot be read – please enter it again');

    action.click();

    expect(modalOpen).toHaveBeenCalledTimes(1);
    expect(modalOpen.mock.calls[0][0]).toBe(KcLlmProviderEditDialogComponent);
    expect(configure).toHaveBeenCalledWith(expect.objectContaining({ providerId: 'openai' }));
  });

  it('says "no address" for a provider without an address', async () => {
    await open([providerOf({ baseUrl: null })]);

    expect(textOf(rows()[0].querySelector('.address'))).toBe('no address');
  });

  it('states in one sentence next to the list that a cloud provider receives the text of the mails', async () => {
    await open([providerOf()]);

    const privacy = host.querySelector('#kc-providers-privacy') as HTMLElement;
    expect(textOf(privacy)).toContain(
      'A provider in the cloud receives the text of your mails and, for Slack accounts in the mode "Summarise with AI", the chat messages with up to three earlier messages of the conversation and the names of their senders',
    );
    expect(textOf(privacy)).toContain('on your own computer');
    expect(privacy.closest('kc-explanation')?.nextElementSibling?.classList.contains('rows')).toBe(true);
  });

  it('never shows a key, only whether one is stored', async () => {
    await open([providerOf({ hasApiKey: true })]);

    expect(host.querySelector('input:not([type="search"])')).toBeNull();
  });

  it('says so when TestApp knows no provider', async () => {
    await open([]);

    expect(textOf(host.querySelector('.empty'))).toContain('does not know any provider yet');
  });

  it('opens the edit dialog for the provider of the row, with the injector of the page', async () => {
    await open([providerOf(), providerOf({ providerId: 'openai', providerName: 'OpenAI' })]);
    const configure = vi.fn();
    const modalOpen = vi
      .spyOn(TestBed.inject(NgbModal), 'open')
      .mockReturnValue({ componentInstance: { configure }, result: Promise.resolve(true), dismiss: vi.fn() } as unknown as NgbModalRef);

    (rows()[1].querySelector('button.edit-button') as HTMLButtonElement).click();

    expect(modalOpen).toHaveBeenCalledTimes(1);
    expect(modalOpen.mock.calls[0][0]).toBe(KcLlmProviderEditDialogComponent);
    expect(modalOpen.mock.calls[0][1]?.injector).toBeDefined();
    expect(configure).toHaveBeenCalledWith(expect.objectContaining({ providerId: 'openai' }));
  });

  it('names the provider in the label of its edit button', async () => {
    await open([providerOf()]);

    const edit = rows()[0].querySelector('button.edit-button') as HTMLButtonElement;
    expect(edit.getAttribute('aria-label')).toBe('Edit provider "DeepSeek"');
    expect(edit.getAttribute('title')).toBe('Edit provider "DeepSeek"');
    expect(textOf(edit)).toBe('');
  });

  it('asks for the small window instead of deleting when a window takes the protected steps', async () => {
    const confirm = vi.fn(() => Promise.resolve());
    await open([providerOf({ providerId: 'other', providerName: 'Other' })], [], { confirm });
    fixture.componentRef.setInput('windowAt', 'home');
    await settle(fixture);
    const { modalOpen } = mockModal(Promise.resolve(true));

    trashOf(rows()[0]).click();
    await afterClick();

    expect(confirm).toHaveBeenCalledWith({ at: 'home', kind: 'provider-delete', ref: 'other' });
    expect(modalOpen).not.toHaveBeenCalled();
    flushReloads([], []);
  });

  it('switches a provider off beside a window after one short question in the card, sending only what switches it off', async () => {
    await open([providerOf({ providerId: 'other', providerName: 'Other' })]);
    fixture.componentRef.setInput('windowAt', 'home');
    await settle(fixture);
    const { modalOpen } = mockModal(Promise.resolve(true));

    (rows()[0].querySelector('.switch-off-button') as HTMLButtonElement).click();
    await settle(fixture);
    http.expectNone('/api/llm/providers/other');
    expect(textOf(rows()[0])).toContain('Switch "Other" off?');
    (rows()[0].querySelector('.switch-off-back') as HTMLButtonElement).click();
    await settle(fixture);
    expect(rows()[0].querySelector('.switch-off-yes')).toBeNull();

    (rows()[0].querySelector('.switch-off-button') as HTMLButtonElement).click();
    await settle(fixture);
    (rows()[0].querySelector('.switch-off-yes') as HTMLButtonElement).click();
    await settle(fixture);
    const sent = http.expectOne({ method: 'PUT', url: '/api/llm/providers/other' });
    // The house takes nothing but the switch and the name from its frame.
    expect(sent.request.body).toEqual({ isEnabled: false });
    sent.flush(null, NO_CONTENT);
    flushReloads([providerOf({ providerId: 'other', providerName: 'Other', isEnabled: false })], []);
    await settle(fixture);

    expect(rows()[0].querySelector('.switch-off-button')).toBeNull();
    expect(modalOpen).not.toHaveBeenCalled();
  });

  it('names what follows where the provider to be switched off serves the default model', async () => {
    await open([providerOf({ providerId: 'other', providerName: 'Other' })], [modelOf({ providerId: 'other', isDefault: true })]);
    fixture.componentRef.setInput('windowAt', 'home');
    await settle(fixture);

    (rows()[0].querySelector('.switch-off-button') as HTMLButtonElement).click();
    await settle(fixture);

    expect(textOf(rows()[0])).toContain('Your default model is one of its models. Your apps then have no default model');
  });

  it('offers no switch-off without a window, since the edit dialog holds the switch there, and none for a provider that is off', async () => {
    await open([providerOf({ providerId: 'on' }), providerOf({ providerId: 'off', providerName: 'Off', isEnabled: false })]);
    expect(host.querySelector('.switch-off-button')).toBeNull();

    fixture.componentRef.setInput('windowAt', 'home');
    await settle(fixture);

    expect(host.querySelectorAll('.switch-off-button').length).toBe(1);
  });

  describe('the search by name', () => {
    const search = (): HTMLInputElement => host.querySelector('.card-head input[type="search"]') as HTMLInputElement;
    const names = (): string[] => rows().map((row) => textOf(row.querySelector('.name')));
    const THREE = [
      providerOf({ providerId: 'openai', providerName: 'OpenAI' }),
      providerOf({ providerId: 'groq', providerName: 'Groq' }),
      providerOf({ providerId: 'ollama', providerName: 'Ollama (local)' }),
      ...Array.from({ length: 6 }, (_, index) => providerOf({ providerId: `extra-${index}`, providerName: `Extra ${index}` })),
    ];

    it('is not offered for a short list', async () => {
      await open(THREE.slice(0, 8));

      expect(search()).toBeNull();
    });

    it('sits in the header with the placeholder, a magnifier button and the discover command beside it', async () => {
      await open(THREE);

      expect(search().placeholder).toBe('Enter name');
      expect(search().getAttribute('aria-label')).toBe('Filter the list by name');
      const button = host.querySelector('.card-head .list-search button') as HTMLButtonElement;
      expect(button.getAttribute('aria-label')).toBe('Search');
      expect(button.querySelector('fa-icon')).not.toBeNull();
      expect(host.querySelector('.card-head .discover-providers')).not.toBeNull();
    });

    it('filters the list by name as it is typed, ignoring letter case', async () => {
      await open(THREE);

      typeInto(search(), 'OL');
      await settle(fixture);

      expect(names()).toEqual(['Ollama (local)']);
    });

    it('the magnifier button applies the term as well', async () => {
      await open(THREE);

      search().value = 'groq';
      (host.querySelector('.card-head .list-search button') as HTMLButtonElement).click();
      await settle(fixture);

      expect(names()).toEqual(['Groq']);
    });

    it('says when nothing matches and shows all again when the term is cleared', async () => {
      await open(THREE);

      typeInto(search(), 'mistral');
      await settle(fixture);
      expect(rows().length).toBe(0);
      expect(textOf(host.querySelector('.no-match'))).toBe('No entry matches "mistral".');

      typeInto(search(), '');
      await settle(fixture);
      expect(rows().length).toBe(9);
      expect(host.querySelector('.no-match')).toBeNull();
    });
  });

  describe('the app hook after a saved key', () => {
    const SYNC_URL = '/api/llm/providers/deepseek/models/sync';
    const dialogOf = (result: Promise<unknown>): NgbModalRef =>
      ({ componentInstance: { configure: vi.fn() }, result, dismiss: vi.fn() }) as unknown as NgbModalRef;
    const saveKeyThroughEditDialog = async (resultDialog: Promise<unknown>): Promise<ReturnType<typeof vi.spyOn>> => {
      const modalOpen = vi
        .spyOn(TestBed.inject(NgbModal), 'open')
        .mockReturnValueOnce(dialogOf(Promise.resolve({ keySavedFor: 'deepseek' })))
        .mockReturnValueOnce(dialogOf(resultDialog));
      (rows()[0].querySelector('button.edit-button') as HTMLButtonElement).click();
      await afterClick();
      return modalOpen;
    };
    const flushSyncReloads = async (): Promise<void> => {
      http.match('/api/llm/models').forEach((request) => request.flush([]));
      http.match('/api/llm/tasks').forEach((request) => request.flush([]));
      http.match('/api/llm/models/sync-log?limit=20').forEach((request) => request.flush([]));
      await afterClick();
    };

    it('leaves the focus on the heading, since the row of the edited provider may move', async () => {
      await open([providerOf()]);

      await saveKeyThroughEditDialog(new Promise(() => undefined));

      expect(document.activeElement).toBe(host.querySelector('#kc-providers-title'));
      http.expectOne({ method: 'POST', url: SYNC_URL }).flush(null, { status: 500, statusText: 'Server Error' });
      await flushSyncReloads();
    });

    it('after a key was saved and the model update answered, afterAiStep runs once the result dialog closed, never behind it', async () => {
      await open([providerOf()]);
      let closeResult: (value: unknown) => void = () => undefined;
      const modalOpen = await saveKeyThroughEditDialog(new Promise((resolve) => (closeResult = resolve)));
      http.expectOne({ method: 'POST', url: SYNC_URL }).flush({ syncedAt: '2026-12-07T10:00:00Z', providers: [], switchedOffProvidersWithKey: [] });
      await flushSyncReloads();

      expect(modalOpen).toHaveBeenCalledTimes(2);
      expect(offerAfterAiStep).not.toHaveBeenCalled();

      closeResult(true);
      await afterClick();

      expect(offerAfterAiStep).toHaveBeenCalledTimes(1);
    });

    it('runs afterAiStep also when the result dialog is dismissed, without an unhandled rejection', async () => {
      await open([providerOf()]);
      let dismissResult: (reason: unknown) => void = () => undefined;
      await saveKeyThroughEditDialog(new Promise((_, reject) => (dismissResult = reject)));
      http.expectOne({ method: 'POST', url: SYNC_URL }).flush({ syncedAt: '2026-12-07T10:00:00Z', providers: [], switchedOffProvidersWithKey: [] });
      await flushSyncReloads();

      dismissResult(new Error('dismissed'));
      await afterClick();

      expect(offerAfterAiStep).toHaveBeenCalledTimes(1);
    });

    it('reads nothing when the model update failed', async () => {
      await open([providerOf()]);
      const modalOpen = await saveKeyThroughEditDialog(Promise.resolve(true));
      http.expectOne({ method: 'POST', url: SYNC_URL }).flush(null, { status: 500, statusText: 'Server Error' });
      await flushSyncReloads();

      expect(modalOpen).toHaveBeenCalledTimes(1);
      expect(offerAfterAiStep).not.toHaveBeenCalled();
    });
  });

  describe('add', () => {
    it('is a round plus icon in the header with a tooltip and an accessible name, no text', async () => {
      await open([providerOf()]);

      const add = host.querySelector('.card-head button.add-provider') as HTMLButtonElement;
      expect(add.getAttribute('title')).toBe('Add provider');
      expect(add.getAttribute('aria-label')).toBe('Add provider');
      expect(textOf(add)).toBe('');
      expect(add.querySelector('svg')?.getAttribute('data-icon')).toBe('plus');
      expect(add.classList.contains('icon-command')).toBe(true);
      expect(add.disabled).toBe(false);
    });

    it('is marked as the next step only while the list is empty', async () => {
      await open([]);
      expect(host.querySelector('button.add-provider')?.classList.contains('tone-attention')).toBe(true);
    });

    it('is not marked when a provider exists', async () => {
      await open([providerOf()]);
      expect(host.querySelector('button.add-provider')?.classList.contains('tone-attention')).toBe(false);
    });

    it('is there although TestApp knows no provider yet, and the empty text points to it', async () => {
      await open([]);

      expect(host.querySelector('.card-head button.add-provider')).not.toBeNull();
      expect(textOf(host.querySelector('.empty'))).toContain('Add one with the plus icon of the card');
    });

    it('opens the add dialog with the injector of the page', async () => {
      await open([providerOf()]);
      const { modalOpen } = mockModal(Promise.resolve(true));

      (host.querySelector('.add-provider') as HTMLButtonElement).click();

      expect(modalOpen).toHaveBeenCalledTimes(1);
      expect(modalOpen.mock.calls[0][0]).toBe(KcLlmProviderAddDialogComponent);
      expect(modalOpen.mock.calls[0][1]?.injector).toBeDefined();
    });

    it('drops the text of an earlier refusal when the dialog opens', async () => {
      await open([providerOf()], [modelOf({ isDefault: false })]);
      mockModal(Promise.resolve(true));
      trashOf(rows()[0]).click();
      await afterClick();
      http.expectOne({ method: 'DELETE', url: '/api/llm/providers/deepseek' }).flush(null, { status: 409, statusText: 'Conflict' });
      await settle(fixture);
      flushReloads([providerOf()], []);
      await settle(fixture);
      expect(alertText()).toContain('default model');

      (host.querySelector('.add-provider') as HTMLButtonElement).click();
      await settle(fixture);

      expect(alertText()).toBe('');
    });
  });

  describe('discover', () => {
    it('is a round magnifier icon in the header next to the plus, with a tooltip and an accessible name, no text', async () => {
      await open([providerOf()]);

      const discover = host.querySelector('.card-head button.discover-providers') as HTMLButtonElement;
      expect(discover.getAttribute('title')).toBe('Discover providers');
      expect(discover.getAttribute('aria-label')).toBe('Discover providers');
      expect(textOf(discover)).toBe('');
      expect(discover.querySelector('svg')?.getAttribute('data-icon')).toBe('magnifying-glass');
      expect(discover.classList.contains('icon-command')).toBe(true);
      expect(discover.disabled).toBe(false);
      expect(discover.nextElementSibling).toBe(host.querySelector('.card-head button.add-provider'));
    });

    it('is there although TestApp knows no provider yet', async () => {
      await open([]);

      expect(host.querySelector('.card-head button.discover-providers')).not.toBeNull();
    });

    it('opens the discover dialog with the injector of the page', async () => {
      await open([providerOf()]);
      const { modalOpen } = mockModal(Promise.resolve(true));

      (host.querySelector('.discover-providers') as HTMLButtonElement).click();

      expect(modalOpen).toHaveBeenCalledTimes(1);
      expect(modalOpen.mock.calls[0][0]).toBe(KcLlmProviderDiscoverDialogComponent);
      expect(modalOpen.mock.calls[0][1]?.injector).toBeDefined();
    });

    it('drops the text of an earlier refusal when the dialog opens', async () => {
      await open([providerOf()], [modelOf({ isDefault: false })]);
      mockModal(Promise.resolve(true));
      trashOf(rows()[0]).click();
      await afterClick();
      http.expectOne({ method: 'DELETE', url: '/api/llm/providers/deepseek' }).flush(null, { status: 409, statusText: 'Conflict' });
      await settle(fixture);
      flushReloads([providerOf()], []);
      await settle(fixture);
      expect(alertText()).toContain('default model');

      (host.querySelector('.discover-providers') as HTMLButtonElement).click();
      await settle(fixture);

      expect(alertText()).toBe('');
    });
  });

  describe('delete', () => {
    const PROVIDERS = [providerOf(), providerOf({ providerId: 'openai', providerName: 'OpenAI' })];

    it('is a trash icon per row with a tooltip and an accessible name that names the provider, no text', async () => {
      await open(PROVIDERS);

      for (const [index, name] of ['DeepSeek', 'OpenAI'].entries()) {
        const trash = trashOf(rows()[index]);
        expect(trash.getAttribute('title')).toBe(`Delete provider "${name}"`);
        expect(trash.getAttribute('aria-label')).toBe(`Delete provider "${name}"`);
        expect(textOf(trash)).toBe('');
        expect(trash.querySelector('svg')?.getAttribute('data-icon')).toBe('trash');
        expect(trash.classList.contains('tone-danger')).toBe(true);
        expect(trash.disabled).toBe(false);
      }
    });

    it('is off, with the reason as tooltip and accessible name, for the provider of the default model only', async () => {
      await open(PROVIDERS, [
        modelOf({ modelId: 'chat', providerId: 'deepseek', isDefault: true }),
        modelOf({ modelId: 'gpt', providerId: 'openai', isDefault: false }),
      ]);

      const blocked = trashOf(rows()[0]);
      expect(blocked.disabled).toBe(true);
      expect(blocked.getAttribute('title')).toBe(
        'Provider "DeepSeek" cannot be deleted: one of its models is the default model. First choose another default model in the card "Models".',
      );
      expect(blocked.getAttribute('aria-label')).toBe(blocked.getAttribute('title'));
      expect(trashOf(rows()[1]).disabled).toBe(false);
      expect(trashOf(rows()[1]).getAttribute('title')).toBe('Delete provider "OpenAI"');
    });

    it('sends nothing and opens no question when the trash of the default model provider is clicked', async () => {
      await open(PROVIDERS, [modelOf({ providerId: 'deepseek', isDefault: true })]);
      const { modalOpen } = mockModal(Promise.resolve(true));

      trashOf(rows()[0]).click();
      await afterClick();

      expect(modalOpen).not.toHaveBeenCalled();
      http.expectNone({ method: 'DELETE', url: '/api/llm/providers/deepseek' });
    });

    it('asks first, with the name of the provider and the warning about its models, and sends nothing before the answer', async () => {
      await open(PROVIDERS);
      const { modalOpen, configure } = mockModal(new Promise(() => undefined));

      trashOf(rows()[1]).click();
      await settle(fixture);

      expect(modalOpen.mock.calls[0][0]).toBe(KcConfirmDialogComponent);
      expect(configure).toHaveBeenCalledWith({
        titleKey: 'ai-settings.provider.delete-title',
        messageKey: 'ai-settings.provider.delete-message',
        messageParams: { name: 'OpenAI' },
        confirmKey: 'ai-settings.provider.delete',
      });
      http.expectNone({ method: 'DELETE', url: '/api/llm/providers/openai' });
    });

    it('sends nothing when the question is cancelled, and allows the next action', async () => {
      await open(PROVIDERS);
      mockModal(Promise.reject(new Error('dismissed')));

      trashOf(rows()[1]).click();
      await afterClick();

      http.expectNone({ method: 'DELETE', url: '/api/llm/providers/openai' });
      expect(trashOf(rows()[1]).disabled).toBe(false);
      expect(trashOf(rows()[0]).disabled).toBe(false);
    });

    it('disables every trash while the question is open, so only one delete runs at a time', async () => {
      await open(PROVIDERS);
      mockModal(new Promise(() => undefined));

      trashOf(rows()[1]).click();
      await settle(fixture);

      expect(trashOf(rows()[0]).disabled).toBe(true);
      expect(trashOf(rows()[1]).disabled).toBe(true);
    });

    it('deletes after the confirmation, reloads the providers and the models, and shows a toast', async () => {
      await open(PROVIDERS, [modelOf({ modelId: 'gpt', providerId: 'openai', isDefault: false })]);
      mockModal(Promise.resolve(true));

      trashOf(rows()[1]).click();
      await afterClick();
      http.expectOne({ method: 'DELETE', url: '/api/llm/providers/openai' }).flush(null, NO_CONTENT);
      flushReloads([PROVIDERS[0]], []);
      await settle(fixture);

      expect(rows().length).toBe(1);
      expect(textOf(rows()[0].querySelector('.name'))).toBe('DeepSeek');
      expect(alertText()).toBe('');
      expect(toastTexts()).toEqual(['ai-settings.provider.deleted']);
    });

    it('moves the focus to the card heading once the delete is confirmed, never onto a destructive button', async () => {
      await open(PROVIDERS, [modelOf({ modelId: 'gpt', providerId: 'openai', isDefault: false })]);
      mockModal(Promise.resolve(true));

      trashOf(rows()[1]).focus();
      trashOf(rows()[1]).click();
      await afterClick();
      http.expectOne({ method: 'DELETE', url: '/api/llm/providers/openai' }).flush(null, NO_CONTENT);
      flushReloads([PROVIDERS[0]], []);
      await settle(fixture);

      expect(document.activeElement).toBe(host.querySelector('#kc-providers-title'));
    });

    it('sends one request when the answer is "yes" and allows the next action afterwards', async () => {
      await open(PROVIDERS);
      mockModal(Promise.resolve(true));

      trashOf(rows()[1]).click();
      await afterClick();
      const deletes = http.match({ method: 'DELETE', url: '/api/llm/providers/openai' });
      expect(deletes.length).toBe(1);
      deletes[0].flush(null, NO_CONTENT);
      flushReloads(PROVIDERS, []);
      await settle(fixture);

      expect(trashOf(rows()[0]).disabled).toBe(false);
    });

    it('explains a 409 in plain words, shows no toast and reloads the lists', async () => {
      await open(PROVIDERS);
      mockModal(Promise.resolve(true));

      trashOf(rows()[1]).click();
      await afterClick();
      http.expectOne({ method: 'DELETE', url: '/api/llm/providers/openai' }).flush(null, { status: 409, statusText: 'Conflict' });
      flushReloads(PROVIDERS, [modelOf({ providerId: 'openai', isDefault: true })]);
      await settle(fixture);

      expect(alertText()).toContain('is the default model');
      expect(toastTexts()).toEqual([]);
      expect(trashOf(rows()[1]).disabled).toBe(true);
    });

    it('says that the provider is gone on a 404 and reloads the lists', async () => {
      await open(PROVIDERS);
      mockModal(Promise.resolve(true));

      trashOf(rows()[1]).click();
      await afterClick();
      http.expectOne({ method: 'DELETE', url: '/api/llm/providers/openai' }).flush(null, { status: 404, statusText: 'Not Found' });
      flushReloads([PROVIDERS[0]], []);
      await settle(fixture);

      expect(alertText()).toContain('no longer exists');
      expect(rows().length).toBe(1);
    });

    it('says that TestApp does not answer when the API is unreachable', async () => {
      await open(PROVIDERS);
      mockModal(Promise.resolve(true));

      trashOf(rows()[1]).click();
      await afterClick();
      http.expectOne({ method: 'DELETE', url: '/api/llm/providers/openai' }).error(new ProgressEvent('error'));
      await settle(fixture);

      expect(alertText()).toContain('TestApp does not answer');
      expect(trashOf(rows()[1]).disabled).toBe(false);
    });
  });

  describe('the IT lock of a company server', () => {
    const lockAnswer = async (providerSettingsLocked: boolean): Promise<void> => {
      TestBed.inject(LlmSettingsPageService).loadAdministration();
      http.expectOne('/api/llm/administration').flush({ providerSettingsLocked });
      await settle(fixture);
    };

    it('hides add, discover, edit and delete and shows the IT note when the provider settings are locked', async () => {
      await open([providerOf()]);
      await lockAnswer(true);

      expect(host.querySelector('.add-provider')).toBeNull();
      expect(host.querySelector('.discover-providers')).toBeNull();
      expect(host.querySelector('.edit-button')).toBeNull();
      expect(host.querySelector('.delete-button')).toBeNull();
      expect(rows().length).toBe(1);
      expect(textOf(host.querySelector('.locked-note'))).toBe(
        "Your company's IT has set the AI providers. You can see them here but not change them. You can still update and choose models.",
      );
    });

    it('still says that a stored key can no longer be read, as text without an edit action, when the settings are locked', async () => {
      await open([providerOf({ keyUnreadable: true })]);
      await lockAnswer(true);

      expect(host.querySelector('.key-unreadable-action')).toBeNull();
      expect(textOf(host.querySelector('.key-unreadable-note'))).toBe('Key cannot be read – please enter it again');
      expect(stateOf(rows()[0], '.key-state').classList.contains('key-unreadable')).toBe(true);
    });

    it('shows only the IT note, not the empty text that points to the hidden plus, when the locked list is empty', async () => {
      await open([]);
      await lockAnswer(true);

      expect(host.querySelector('.empty')).toBeNull();
      expect(host.querySelector('.locked-note')).not.toBeNull();
    });

    it('keeps every command when nothing is locked', async () => {
      await open([providerOf()]);
      await lockAnswer(false);

      expect(host.querySelector('.add-provider')).not.toBeNull();
      expect(host.querySelector('.discover-providers')).not.toBeNull();
      expect(host.querySelector('.edit-button')).not.toBeNull();
      expect(host.querySelector('.delete-button')).not.toBeNull();
      expect(host.querySelector('.locked-note')).toBeNull();
    });

    it('switches to the locked state at once, without a reload, when a delete answers the lock of a page opened before it', async () => {
      await open([providerOf(), providerOf({ providerId: 'openai', providerName: 'OpenAI' })]);
      await lockAnswer(false);
      mockModal(Promise.resolve(true));

      trashOf(rows()[1]).click();
      await afterClick();
      http
        .expectOne({ method: 'DELETE', url: '/api/llm/providers/openai' })
        .flush({ status: 403, title: 'providerSettingsLocked' }, { status: 403, statusText: 'Forbidden' });
      await settle(fixture);

      expect(textOf(host.querySelector('.locked-note'))).toBe(
        "Your company's IT has set the AI providers. You can see them here but not change them. You can still update and choose models.",
      );
      expect(host.querySelector('.add-provider')).toBeNull();
      expect(host.querySelector('.discover-providers')).toBeNull();
      expect(host.querySelector('.edit-button')).toBeNull();
      expect(host.querySelector('.delete-button')).toBeNull();
      expect(rows().length).toBe(2);
      http.expectNone('/api/llm/administration');
    });

    it('keeps every command when the lock cannot be read (the API still refuses)', async () => {
      await open([providerOf()]);
      TestBed.inject(LlmSettingsPageService).loadAdministration();
      http.expectOne('/api/llm/administration').flush(null, { status: 500, statusText: 'Server Error' });
      await settle(fixture);

      expect(host.querySelector('.add-provider')).not.toBeNull();
      expect(host.querySelector('.locked-note')).toBeNull();
    });
  });

  describe('while providers are shared from another app', () => {
    const shared = providerOf({ providerId: 'shared', providerName: 'Shared', isShared: true });
    const own = providerOf({ providerId: 'own', providerName: 'Own' });
    const empty = providerOf({ providerId: 'anthropic', providerName: 'Anthropic', hasApiKey: false });
    const local = providerOf({ providerId: 'ollama', providerName: 'Ollama', requiresApiKey: false, hasApiKey: false });
    const unused = providerOf({ providerId: 'lmstudio', providerName: 'LM Studio', requiresApiKey: false, hasApiKey: false, isEnabled: false });
    // Enough further entries for the card to offer its search.
    const longList = Array.from({ length: 7 }, (_, index) => providerOf({ providerId: `spare-${index}`, providerName: `Spare ${index}`, hasApiKey: false }));
    const others = (): HTMLDetailsElement => host.querySelector('details.other-providers') as HTMLDetailsElement;
    const names = (scope: Element): string[] => Array.from(scope.querySelectorAll('li.provider-row .name'), (name) => textOf(name));

    it('lists the shared ones and those in use, the rest in a closed part without a warning', async () => {
      await open([shared, own, empty, local, unused]);

      expect(names(host.querySelector('.card-body > ul.rows') as Element)).toEqual(['Shared', 'Own', 'Ollama']);
      expect(others().open).toBe(false);
      expect(textOf(others().querySelector('summary'))).toBe('A provider of this app only (2)');
      expect(names(others())).toEqual(['Anthropic', 'LM Studio']);
      expect(others().querySelector('.key-missing')).toBeNull();
      expect(others().querySelector('.edit-button')).not.toBeNull();
    });

    it('draws no empty list when a search finds only something in the closed part', async () => {
      await open([shared, empty, ...longList]);

      typeInto(host.querySelector('#kc-providers-search') as HTMLInputElement, 'anthr');
      await settle(fixture);

      expect(host.querySelector('.card-body > ul.rows')).toBeNull();
    });

    it('opens the closed part for a search that finds something in it', async () => {
      await open([shared, empty, ...longList]);

      typeInto(host.querySelector('#kc-providers-search') as HTMLInputElement, 'anthr');
      await settle(fixture);

      expect(others().open).toBe(true);
    });

    it('lists everything as before without a shared provider', async () => {
      await open([own, empty]);

      expect(others()).toBeNull();
      expect(names(host)).toEqual(['Own', 'Anthropic']);
      expect(host.querySelector('.key-missing')).not.toBeNull();
    });
  });

  it('shows at the provider why its models were not fetched after the discovery', async () => {
    await open([providerOf({ providerId: 'ollama', providerName: 'Ollama' })]);
    const page = TestBed.inject(LlmSettingsPageService);
    page
      .importProviders([
        {
          providerId: 'ollama',
          providerName: 'Ollama',
          baseUrl: 'http://localhost:11434/v1/',
          apiVersion: null,
          requiresApiKey: false,
          docsUrl: null,
          source: 'catalog',
          connectivity: 'Reachable',
        },
      ])
      .subscribe();
    http.expectOne({ method: 'POST', url: '/api/llm/providers' }).flush(null, NO_CONTENT);
    http.expectOne('/api/llm/providers/ollama/models/sync').flush(null, { status: 500, statusText: 'x' });
    http
      .match((request) => request.method === 'GET')
      .filter((request) => !request.cancelled)
      .forEach((request) => request.flush(request.request.url === '/api/llm/providers' ? [providerOf({ providerId: 'ollama', providerName: 'Ollama' })] : []));
    await settle(fixture);

    expect(textOf(rows()[0].querySelector('.fetch-failed'))).toBe('The models were not fetched: That did not work. Please try again.');
  });

  describe('where a provider is', () => {
    const listed = (): string => textOf(host.querySelector('.locations li'));

    it.each([
      ['http://192.168.1.20:11434/v1/', 'On another computer in your network'],
      ['https://api.deepseek.com/v1/', 'Outside the computer TestApp runs on'],
    ])('shows %s in the row and says where it is in the explanation', async (baseUrl, text) => {
      await open([providerOf({ baseUrl })]);

      expect(textOf(rows()[0].querySelector('.address'))).toBe(baseUrl);
      expect(rows()[0].querySelector('.location')).toBeNull();
      expect(listed()).toContain(text);
    });

    it('also says in the row that a provider is on this computer', async () => {
      await open([providerOf({ baseUrl: 'http://localhost:11434/v1/' })]);

      expect(textOf(rows()[0].querySelector('.location'))).toBe('On the computer TestApp runs on');
      expect(listed()).toContain('On the computer TestApp runs on');
    });

    it('says that there is no address', async () => {
      await open([providerOf({ baseUrl: null })]);

      expect(textOf(rows()[0].querySelector('.address'))).toBe('no address');
      expect(listed()).toContain('no address');
    });
  });
});

describe('KcLlmProvidersCardComponent with the real edit dialog', () => {
  const notifier: { error: Mock<(textKey: string) => void>; success: Mock<(textKey: string) => void> } = {
    error: vi.fn<(textKey: string) => void>(),
    success: vi.fn<(textKey: string) => void>(),
  };

  beforeEach(() => {
    notifier.error.mockClear();
    notifier.success.mockClear();
  });

  let fixture: ComponentFixture<KcLlmProvidersCardComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;
  let opened: ReturnType<typeof vi.spyOn>;
  const afterAiStep = vi.fn();

  const withoutAnimation = (): NgbConfig => Object.assign(new NgbConfig(), { animation: false });
  const open = async (): Promise<void> => {
    afterAiStep.mockClear();
    TestBed.configureTestingModule({
      imports: [KcLlmProvidersCardComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        LlmSettingsPageService,
        kcTestTranslation(),
        { provide: NgbConfig, useFactory: withoutAnimation },
        { provide: KC_LLM_HOOKS, useValue: { afterAiStep } },
        kcTestConfig({ notifier }),
      ],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    opened = vi.spyOn(TestBed.inject(NgbModal), 'open');
    TestBed.inject(LlmSettingsPageService).load();
    http.expectOne('/api/llm/providers').flush([providerOf()]);
    http.expectOne('/api/llm/models').flush([]);
    http.expectOne('/api/llm/tasks').flush([]);
    fixture = TestBed.createComponent(KcLlmProvidersCardComponent);
    host = fixture.nativeElement as HTMLElement;
    await settle(fixture);
  };

  const nextFrame = (): Promise<void> => new Promise((resolve) => requestAnimationFrame(() => resolve()));
  const render = async (): Promise<void> => {
    TestBed.inject(ApplicationRef).tick();
    await settle(fixture);
    TestBed.inject(ApplicationRef).tick();
  };
  const inModal = <T extends HTMLElement>(selector: string): T => document.body.querySelector(selector) as T;
  const modalOpen = (): boolean => document.body.querySelector('ngb-modal-window') !== null;
  const dialog = (): KcLlmProviderEditDialogComponent => (opened.mock.results[0].value as NgbModalRef).componentInstance as KcLlmProviderEditDialogComponent;
  const pressEscape = async (): Promise<void> => {
    inModal('ngb-modal-window').dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));
    await nextFrame();
    await render();
  };
  const openDialogAndType = async (): Promise<void> => {
    (host.querySelector('li.provider-row button.edit-button') as HTMLButtonElement).click();
    await render();
    typeInto(inModal<HTMLInputElement>('#kc-provider-edit-key'), SECRET_KEY);
    await render();
  };
  const toastTexts = (): string[] => notifier.success.mock.calls.map(([key]) => key);

  afterEach(() => {
    try {
      TestBed.inject(NgbModal).dismissAll();
      http.verify({ ignoreCancelled: true });
    } finally {
      TestBed.resetTestingModule();
    }
  });

  const flushProviderSync = async (answer: object): Promise<void> => {
    http.expectOne({ method: 'POST', url: '/api/llm/providers/deepseek/models/sync' }).flush(answer);
    http.match('/api/llm/models').forEach((entry) => entry.flush([]));
    http.match('/api/llm/tasks').forEach((entry) => entry.flush([]));
    http.match('/api/llm/models/sync-log?limit=20').forEach((entry) => entry.flush([]));
    await render();
  };

  it('does not close with Esc while the save runs, and the save still ends as the owner saw it (saved, toast, closed)', async () => {
    await open();
    await openDialogAndType();
    inModal<HTMLButtonElement>('#kc-provider-edit-submit').click();
    await render();
    const request = http.expectOne({ method: 'PUT', url: '/api/llm/providers/deepseek' });

    await pressEscape();

    expect(modalOpen()).toBe(true);
    expect(inModal<HTMLButtonElement>('#kc-provider-edit-cancel').disabled).toBe(true);
    request.flush(null, { status: 204, statusText: 'No Content' });
    http.match('/api/llm/providers').forEach((entry) => entry.flush([providerOf()]));
    http.match('/api/llm/models').forEach((entry) => entry.flush([]));
    http.match('/api/llm/tasks').forEach((entry) => entry.flush([]));
    await render();
    expect(modalOpen()).toBe(false);
    expect(toastTexts()).toEqual(['common.saved']);
    await flushProviderSync({ syncedAt: '2026-12-07T10:00:00Z', providers: [], switchedOffProvidersWithKey: [] });
  });

  it('switches the provider on with the saved key, fetches and tests its models at once and shows the result with the new default', async () => {
    await open();
    await openDialogAndType();
    expect(inModal<HTMLInputElement>('#kc-provider-edit-enabled').checked).toBe(true);
    inModal<HTMLButtonElement>('#kc-provider-edit-submit').click();
    await render();
    const request = http.expectOne({ method: 'PUT', url: '/api/llm/providers/deepseek' });
    expect((request.request.body as { isEnabled: boolean }).isEnabled).toBe(true);
    request.flush(null, { status: 204, statusText: 'No Content' });
    http.match('/api/llm/providers').forEach((entry) => entry.flush([providerOf()]));
    http.match('/api/llm/models').forEach((entry) => entry.flush([]));
    http.match('/api/llm/tasks').forEach((entry) => entry.flush([]));
    await render();

    await flushProviderSync({
      syncedAt: '2026-12-07T10:00:00Z',
      providers: [{ providerId: 'deepseek', newModelsCount: 2, failedModelsCount: 0, deactivatedModelsCount: 0, skipped: null, listIncomplete: false }],
      defaultModelName: 'DeepSeek Flash',
      switchedOffProvidersWithKey: [],
    });

    expect(textOf(inModal('#kc-model-sync-default'))).toBe('Default model set to: DeepSeek Flash');
  });

  it('after a saved key the sync result dialog closes and afterAiStep runs once', async () => {
    await open();
    await openDialogAndType();
    inModal<HTMLButtonElement>('#kc-provider-edit-submit').click();
    await render();
    http.expectOne({ method: 'PUT', url: '/api/llm/providers/deepseek' }).flush(null, { status: 204, statusText: 'No Content' });
    http.match('/api/llm/providers').forEach((entry) => entry.flush([providerOf()]));
    http.match('/api/llm/models').forEach((entry) => entry.flush([]));
    http.match('/api/llm/tasks').forEach((entry) => entry.flush([]));
    await render();
    await flushProviderSync({
      syncedAt: '2026-12-07T10:00:00Z',
      providers: [{ providerId: 'deepseek', newModelsCount: 1, failedModelsCount: 0, deactivatedModelsCount: 0, skipped: null, listIncomplete: false }],
      defaultModelName: 'DeepSeek Flash',
      switchedOffProvidersWithKey: [],
    });
    expect(modalOpen()).toBe(true);
    expect(afterAiStep).not.toHaveBeenCalled();

    inModal<HTMLButtonElement>('#kc-model-sync-close').click();
    await nextFrame();
    await render();

    expect(modalOpen()).toBe(false);
    expect(afterAiStep).toHaveBeenCalledTimes(1);
  });

  it('says in the result that the provider refused a wrong key', async () => {
    await open();
    await openDialogAndType();
    inModal<HTMLButtonElement>('#kc-provider-edit-submit').click();
    await render();
    http.expectOne({ method: 'PUT', url: '/api/llm/providers/deepseek' }).flush(null, { status: 204, statusText: 'No Content' });
    http.match('/api/llm/providers').forEach((entry) => entry.flush([providerOf()]));
    http.match('/api/llm/models').forEach((entry) => entry.flush([]));
    http.match('/api/llm/tasks').forEach((entry) => entry.flush([]));
    await render();

    await flushProviderSync({
      syncedAt: '2026-12-07T10:00:00Z',
      providers: [{ providerId: 'deepseek', newModelsCount: 0, failedModelsCount: 0, deactivatedModelsCount: 0, skipped: 'KeyRejected', listIncomplete: false }],
      defaultModelName: null,
      switchedOffProvidersWithKey: [],
    });

    expect(textOf(inModal('.skipped'))).toContain('The provider refused the key.');
  });

  it('fetches no models when the save carried no key', async () => {
    await open();
    (host.querySelector('li.provider-row button.edit-button') as HTMLButtonElement).click();
    await render();
    inModal<HTMLButtonElement>('#kc-provider-edit-submit').click();
    await render();
    http.expectOne({ method: 'PUT', url: '/api/llm/providers/deepseek' }).flush(null, { status: 204, statusText: 'No Content' });
    http.match('/api/llm/providers').forEach((entry) => entry.flush([providerOf()]));
    http.match('/api/llm/models').forEach((entry) => entry.flush([]));
    http.match('/api/llm/tasks').forEach((entry) => entry.flush([]));
    await render();

    http.expectNone({ method: 'POST', url: '/api/llm/providers/deepseek/models/sync' });
  });

  it('keeps a typed key on Esc; cancel closes the dialog and the key is gone from the field and the model', async () => {
    await open();
    await openDialogAndType();
    const instance = dialog();
    expect(instance.apiKey()).toBe(SECRET_KEY);

    await pressEscape();
    expect(modalOpen()).toBe(true);

    inModal<HTMLButtonElement>('#kc-provider-edit-cancel').click();
    await render();

    expect(modalOpen()).toBe(false);
    expect(instance.apiKey()).toBe('');
    expect(document.body.innerHTML).not.toContain(SECRET_KEY);
    expect(toastTexts()).toEqual([]);
  });

  it('is named by its title', async () => {
    await open();
    await openDialogAndType();

    expect(modalAccessibleName()).toBe('Edit provider "DeepSeek"');
  });

  it('closes when the page ends during the save (browser back), with no toast and no key left', async () => {
    await open();
    await openDialogAndType();
    const instance = dialog();
    inModal<HTMLButtonElement>('#kc-provider-edit-submit').click();
    await render();

    fixture.destroy();
    await render();

    expect(modalOpen()).toBe(false);
    expect(instance.apiKey()).toBe('');
    expect(toastTexts()).toEqual([]);
  });

  it('closes by itself when the session ends during the save (401), with no toast and no key left', async () => {
    await open();
    await openDialogAndType();
    const instance = dialog();
    inModal<HTMLButtonElement>('#kc-provider-edit-submit').click();
    await render();

    http.expectOne({ method: 'PUT', url: '/api/llm/providers/deepseek' }).flush(null, { status: 401, statusText: 'Unauthorized' });
    await render();
    expect(modalOpen()).toBe(false);
    expect(toastTexts()).toEqual([]);
    expect(instance.apiKey()).toBe('');
  });

  describe('the add dialog', () => {
    const openAddDialog = async (): Promise<void> => {
      (host.querySelector('button.add-provider') as HTMLButtonElement).click();
      await render();
    };
    const addDialog = (): KcLlmProviderAddDialogComponent => (opened.mock.results[0].value as NgbModalRef).componentInstance as KcLlmProviderAddDialogComponent;

    it('opens from the plus icon and is named by its title', async () => {
      await open();

      await openAddDialog();

      expect(modalOpen()).toBe(true);
      expect(modalAccessibleName()).toBe('Add provider');
    });

    it('closes with Esc while nothing is typed', async () => {
      await open();
      await openAddDialog();

      await pressEscape();

      expect(modalOpen()).toBe(false);
    });

    it('keeps typed input on Esc and a click on the backdrop; cancel closes it and the key is gone', async () => {
      await open();
      await openAddDialog();
      typeInto(inModal<HTMLInputElement>('#kc-provider-add-key'), SECRET_KEY);
      await render();
      const instance = addDialog();

      await pressEscape();
      inModal('ngb-modal-window').click();
      await nextFrame();
      await render();

      expect(modalOpen()).toBe(true);
      expect(instance.apiKey()).toBe(SECRET_KEY);
      inModal<HTMLButtonElement>('#kc-provider-add-cancel').click();
      await render();
      expect(modalOpen()).toBe(false);
      expect(instance.apiKey()).toBe('');
      expect(document.body.innerHTML).not.toContain(SECRET_KEY);
      expect(toastTexts()).toEqual([]);
    });

    it('does not close with Esc while the save runs, and then saves, shows the toast, closes and lists the new provider', async () => {
      await open();
      await openAddDialog();
      typeInto(inModal<HTMLInputElement>('#kc-provider-add-id'), 'my-ai');
      typeInto(inModal<HTMLInputElement>('#kc-provider-add-name'), 'My AI');
      typeInto(inModal<HTMLInputElement>('#kc-provider-add-key'), SECRET_KEY);
      await render();
      inModal<HTMLButtonElement>('#kc-provider-add-submit').click();
      await render();
      const request = http.expectOne({ method: 'POST', url: '/api/llm/providers' });
      expect((request.request.body as { apiKey: string }).apiKey).toBe(SECRET_KEY);

      await pressEscape();

      expect(modalOpen()).toBe(true);
      expect(inModal<HTMLButtonElement>('#kc-provider-add-cancel').disabled).toBe(true);
      request.flush(null, { status: 204, statusText: 'No Content' });
      http.match('/api/llm/providers').forEach((entry) => entry.flush([providerOf(), providerOf({ providerId: 'my-ai', providerName: 'My AI', isEnabled: false })]));
      http.match('/api/llm/models').forEach((entry) => entry.flush([]));
      http.match('/api/llm/tasks').forEach((entry) => entry.flush([]));
      await render();
      expect(modalOpen()).toBe(false);
      expect(toastTexts()).toEqual(['common.saved']);
      expect(host.querySelectorAll('li.provider-row').length).toBe(2);
      expect(document.body.innerHTML).not.toContain(SECRET_KEY);
      http.expectOne({ method: 'POST', url: '/api/llm/providers/my-ai/models/sync' }).flush({ syncedAt: '2026-12-07T10:00:00Z', providers: [] });
      http.match('/api/llm/models').forEach((entry) => entry.flush([]));
      http.match('/api/llm/tasks').forEach((entry) => entry.flush([]));
      http.match('/api/llm/models/sync-log?limit=20').forEach((entry) => entry.flush([]));
      await render();
    });

    it('closes when the page ends during the save, with no toast and no key left', async () => {
      await open();
      await openAddDialog();
      typeInto(inModal<HTMLInputElement>('#kc-provider-add-id'), 'my-ai');
      typeInto(inModal<HTMLInputElement>('#kc-provider-add-name'), 'My AI');
      typeInto(inModal<HTMLInputElement>('#kc-provider-add-key'), SECRET_KEY);
      await render();
      const instance = addDialog();
      inModal<HTMLButtonElement>('#kc-provider-add-submit').click();
      await render();

      fixture.destroy();
      await render();

      expect(modalOpen()).toBe(false);
      expect(instance.apiKey()).toBe('');
      expect(toastTexts()).toEqual([]);
    });

    it('closes by itself when the session ends during the save (401), with no toast and no key left', async () => {
      await open();
      await openAddDialog();
      typeInto(inModal<HTMLInputElement>('#kc-provider-add-id'), 'my-ai');
      typeInto(inModal<HTMLInputElement>('#kc-provider-add-name'), 'My AI');
      typeInto(inModal<HTMLInputElement>('#kc-provider-add-key'), SECRET_KEY);
      await render();
      const instance = addDialog();
      inModal<HTMLButtonElement>('#kc-provider-add-submit').click();
      await render();

      http.expectOne({ method: 'POST', url: '/api/llm/providers' }).flush(null, { status: 401, statusText: 'Unauthorized' });
      await render();
      expect(modalOpen()).toBe(false);
      expect(toastTexts()).toEqual([]);
      expect(instance.apiKey()).toBe('');
    });
  });

  describe('the discover dialog', () => {
    const openDiscoverDialog = async (): Promise<void> => {
      (host.querySelector('button.discover-providers') as HTMLButtonElement).click();
      await render();
    };
    const candidates = {
      webSearch: 'NotAvailable',
      candidates: [
        { providerId: 'groq', providerName: 'Groq', baseUrl: 'https://api.groq.com/openai/v1/', requiresApiKey: true, connectivity: 'Reachable' },
        { providerId: 'xai', providerName: 'xAI', baseUrl: 'https://api.x.ai/v1/', requiresApiKey: true, connectivity: 'Unreachable' },
      ],
    };

    it('opens from the magnifier icon, is named by its title and asks the API', async () => {
      await open();

      await openDiscoverDialog();

      expect(modalOpen()).toBe(true);
      expect(modalAccessibleName()).toBe('Discover providers');
      http.expectOne({ method: 'POST', url: '/api/llm/providers/discover' }).flush(candidates);
      await render();
      expect(document.body.querySelectorAll('ngb-modal-window li.candidate').length).toBe(2);
    });

    it('closes with Esc while the list loads, and the request is dropped', async () => {
      await open();
      await openDiscoverDialog();
      const request = http.expectOne({ method: 'POST', url: '/api/llm/providers/discover' });

      await pressEscape();

      expect(modalOpen()).toBe(false);
      expect(request.cancelled).toBe(true);
    });

    it('does not close with Esc while the providers are created, and then lists them, reloads and shows the toast', async () => {
      await open();
      await openDiscoverDialog();
      http.expectOne({ method: 'POST', url: '/api/llm/providers/discover' }).flush(candidates);
      await render();
      inModal<HTMLInputElement>('ngb-modal-window li.candidate input[type="checkbox"]').click();
      await render();
      inModal<HTMLButtonElement>('#kc-provider-discover-adopt').click();
      await render();
      const request = http.expectOne({ method: 'POST', url: '/api/llm/providers' });

      await pressEscape();

      expect(modalOpen()).toBe(true);
      expect(inModal<HTMLButtonElement>('#kc-provider-discover-cancel').disabled).toBe(true);
      request.flush(null, { status: 204, statusText: 'No Content' });
      http.match('/api/llm/providers').forEach((entry) => entry.flush([providerOf(), providerOf({ providerId: 'groq', providerName: 'Groq', isEnabled: false })]));
      http.match('/api/llm/models').forEach((entry) => entry.flush([]));
      http.match('/api/llm/tasks').forEach((entry) => entry.flush([]));
      await render();
      expect(modalOpen()).toBe(true);
      expect(textOf(inModal('#kc-provider-discover-results'))).toBe('Groq added');
      expect(toastTexts()).toEqual(['common.saved']);
      expect(host.querySelectorAll('li.provider-row').length).toBe(2);

      inModal<HTMLButtonElement>('#kc-provider-discover-close').click();
      await render();
      expect(modalOpen()).toBe(false);
    });

    it('fetches the models of an adopted local provider at once', async () => {
      await open();
      await openDiscoverDialog();
      const local = { providerId: 'ollama', providerName: 'Ollama', baseUrl: 'http://localhost:11434/v1/', requiresApiKey: false, connectivity: 'Reachable' };
      http.expectOne({ method: 'POST', url: '/api/llm/providers/discover' }).flush({ webSearch: 'NotAvailable', candidates: [local] });
      await render();
      inModal<HTMLInputElement>('ngb-modal-window li.candidate input[type="checkbox"]').click();
      await render();
      inModal<HTMLButtonElement>('#kc-provider-discover-adopt').click();
      await render();
      const request = http.expectOne({ method: 'POST', url: '/api/llm/providers' });
      expect(request.request.body).toMatchObject({ isEnabled: true, requiresApiKey: false });
      request.flush(null, { status: 204, statusText: 'No Content' });
      await render();

      const sync = http.expectOne((candidate) => candidate.method === 'POST' && candidate.url.includes('/ollama') && candidate.url.includes('sync'));
      sync.flush(null, { status: 409, statusText: 'Conflict' });
      http.match(() => true).forEach((entry) => entry.flush([]));
      await render();
    });

    it('closes when the page ends during the creating, with no toast and no further request', async () => {
      await open();
      await openDiscoverDialog();
      http.expectOne({ method: 'POST', url: '/api/llm/providers/discover' }).flush(candidates);
      await render();
      inModal<HTMLInputElement>('ngb-modal-window li.candidate input[type="checkbox"]').click();
      await render();
      inModal<HTMLButtonElement>('#kc-provider-discover-adopt').click();
      await render();

      fixture.destroy();
      await render();

      expect(modalOpen()).toBe(false);
      expect(toastTexts()).toEqual([]);
    });

    it('closes by itself when the session ends while the list loads (401), with no text', async () => {
      await open();
      await openDiscoverDialog();

      http.expectOne({ method: 'POST', url: '/api/llm/providers/discover' }).flush(null, { status: 401, statusText: 'Unauthorized' });
      await render();
      expect(modalOpen()).toBe(false);
      expect(toastTexts()).toEqual([]);
    });
  });

  describe('the delete question', () => {
    const openQuestion = async (): Promise<void> => {
      (host.querySelector('li.provider-row button.delete-button') as HTMLButtonElement).click();
      await render();
    };

    it('is named by its title and says that the models go with the provider', async () => {
      await open();

      await openQuestion();

      expect(modalAccessibleName()).toBe('Delete the provider?');
      expect(textOf(inModal('ngb-modal-window .modal-body'))).toBe(
        'The provider "DeepSeek" is deleted from TestApp together with all its models and its stored key. This cannot be undone.',
      );
    });

    it('sends nothing when it is closed with Esc or when the page ends', async () => {
      await open();
      await openQuestion();

      await pressEscape();
      expect(modalOpen()).toBe(false);
      http.expectNone({ method: 'DELETE', url: '/api/llm/providers/deepseek' });

      await openQuestion();
      fixture.destroy();
      await render();
      expect(modalOpen()).toBe(false);
      http.expectNone({ method: 'DELETE', url: '/api/llm/providers/deepseek' });
    });

    it('deletes through the real question: the confirm button sends DELETE, the lists reload and the toast follows', async () => {
      await open();
      await openQuestion();

      inModal<HTMLButtonElement>('ngb-modal-window .btn-danger').click();
      await render();
      http.expectOne({ method: 'DELETE', url: '/api/llm/providers/deepseek' }).flush(null, { status: 204, statusText: 'No Content' });
      http.match('/api/llm/providers').forEach((entry) => entry.flush([]));
      http.match('/api/llm/models').forEach((entry) => entry.flush([]));
      http.match('/api/llm/tasks').forEach((entry) => entry.flush([]));
      await render();

      expect(modalOpen()).toBe(false);
      expect(host.querySelectorAll('li.provider-row').length).toBe(0);
      expect(toastTexts()).toEqual(['ai-settings.provider.deleted']);
    });
  });

  describe('typed input of the edit dialog', () => {
    it('stays on Esc and a click on the backdrop', async () => {
      await open();
      await openDialogAndType();

      await pressEscape();
      inModal('ngb-modal-window').click();
      await nextFrame();
      await render();

      expect(modalOpen()).toBe(true);
    });
  });
});
