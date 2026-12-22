// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Type } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { NgbActiveModal } from '@ng-bootstrap/ng-bootstrap';
import { settle, textOf } from '../../testing/dom.testing';
import { kcTestConfig } from '../../testing/kc-test-config.testing';
import { kcTestTranslation, useEnglish } from '../../testing/kc-translation.testing';
import { modelOf, providerOf } from '../../testing/llm-settings.testing';
import { KcLlmModelAddDialogComponent } from '../models/model-add-dialog/model-add-dialog.component';
import { KcLlmModelsCardComponent } from '../models/kc-llm-models-card/kc-llm-models-card.component';
import { KcLlmProvidersCardComponent } from '../providers/kc-llm-providers-card/kc-llm-providers-card.component';
import { normalizeProvider } from '../shared/normalize-provider.helper';
import { LlmSettingsPageService } from './llm-settings-page.service';

const SHARED = providerOf({ providerId: 'openai', providerName: 'OpenAI', isShared: true });
const OWN = providerOf({ providerId: 'ollama', providerName: 'Ollama', requiresApiKey: false, hasApiKey: false });
const MODELS = [
  modelOf({ modelId: 'gpt', modelName: 'GPT', providerId: 'openai' }),
  modelOf({ modelId: 'llama', modelName: 'Llama', providerId: 'ollama' }),
];
const MANAGED_BODY = { title: 'llmManagedElsewhere' };
const MANAGED = { status: 409, statusText: 'Conflict' };
const MANAGED_KEY = 'ai-settings.provider.error.managed-elsewhere';

describe('shared providers on the AI page', () => {
  let http: HttpTestingController;
  let page: LlmSettingsPageService;

  const setUp = (): void => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        LlmSettingsPageService,
        { provide: NgbActiveModal, useValue: { close: vi.fn(), dismiss: vi.fn() } },
        kcTestTranslation(),
        kcTestConfig(),
      ],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    page = TestBed.inject(LlmSettingsPageService);
    page.load();
    http.expectOne('/api/llm/providers').flush([SHARED, OWN]);
    http.expectOne('/api/llm/models').flush(MODELS);
    http.expectOne('/api/llm/tasks').flush([]);
  };

  const render = async <T>(component: Type<T>): Promise<{ fixture: ComponentFixture<T>; host: HTMLElement }> => {
    const fixture = TestBed.createComponent(component);
    await settle(fixture);
    return { fixture, host: fixture.nativeElement as HTMLElement };
  };

  const reloads = (): void => {
    http.match('/api/llm/providers').forEach((request) => request.flush([SHARED, OWN]));
    http.match('/api/llm/models').forEach((request) => request.flush(MODELS));
    http.match('/api/llm/tasks').forEach((request) => request.flush([]));
  };

  afterEach(() => {
    http?.verify();
    TestBed.resetTestingModule();
  });

  it('reads a provider of an older API as not shared', () => {
    expect(normalizeProvider({ ...OWN, isShared: undefined }).isShared).toBe(false);
  });

  it('shows a shared provider without pencil and trash and says where it is managed', async () => {
    setUp();
    page.setManagedSource({ name: 'Hub', address: 'https://hub.example.com' });
    const { host } = await render(KcLlmProvidersCardComponent);

    const [shared, own] = Array.from(host.querySelectorAll<HTMLElement>('li.provider-row'));
    expect(shared.querySelector('.edit-button')).toBeNull();
    expect(shared.querySelector('.delete-button')).toBeNull();
    expect(own.querySelector('.edit-button')).not.toBeNull();
    expect(textOf(shared.querySelector('.managed-note'))).toBe('Managed in Hub');
    expect(shared.querySelector('.managed-note a')?.getAttribute('href')).toBe('https://hub.example.com');
    expect(own.querySelector('.managed-note')).toBeNull();
  });

  it('says it is managed in another app while the source is not known, and gives no way to the edit dialog', async () => {
    setUp();
    reloads();
    const { host } = await render(KcLlmProvidersCardComponent);

    expect(textOf(host.querySelector('.managed-note'))).toBe('Managed in another app');
  });

  it('keeps an unreadable key of a shared provider as plain text', async () => {
    TestBed.resetTestingModule();
    setUp();
    page.load();
    http.match('/api/llm/providers').forEach((request) => request.flush([{ ...SHARED, keyUnreadable: true }]));
    http.match('/api/llm/models').forEach((request) => request.flush([]));
    http.match('/api/llm/tasks').forEach((request) => request.flush([]));
    const { host } = await render(KcLlmProvidersCardComponent);

    expect(host.querySelector('button.key-unreadable-action')).toBeNull();
    expect(host.querySelector('.key-unreadable-note')).not.toBeNull();
  });

  it('offers no switch and no trash for the models of a shared provider', async () => {
    setUp();
    const { host } = await render(KcLlmModelsCardComponent);

    const [shared, own] = Array.from(host.querySelectorAll<HTMLElement>('li.model-row'));
    expect(shared.querySelector('.switch-button')).toBeNull();
    expect(shared.querySelector('.delete-button')).toBeNull();
    expect(shared.querySelector('.make-default-button')).not.toBeNull();
    expect(own.querySelector('.switch-button')).not.toBeNull();
    expect(own.querySelector('.delete-button')).not.toBeNull();
  });

  it('does not offer a shared provider for a new model', async () => {
    setUp();
    const { host } = await render(KcLlmModelAddDialogComponent);

    expect(Array.from(host.querySelectorAll('option')).map((option) => option.value)).toEqual(['ollama']);
  });

  it('names the other app when saving a provider is refused as managed elsewhere', () => {
    setUp();
    let errorKey: string | null = null;
    const form = { providerName: 'x', baseUrl: '', apiVersion: '', apiKey: '', requiresApiKey: true, isEnabled: true, priority: 1 };
    page.saveProvider(SHARED, form as never).subscribe((outcome) => (errorKey = outcome.errorKey));
    http.expectOne((request) => request.method === 'PUT').flush(MANAGED_BODY, MANAGED);
    reloads();

    expect(errorKey).toBe(MANAGED_KEY);
  });

  it('keeps the own 409 text for a refusal without that title', () => {
    setUp();
    let key: string | null = null;
    page.deleteProvider('openai').subscribe((answer) => (key = answer));
    http.expectOne((request) => request.method === 'DELETE').flush(null, MANAGED);
    reloads();

    expect(key).toBe('ai-settings.provider.error.is-default');
  });

  it.each([
    ['delete a provider', () => page.deleteProvider('openai')],
    ['delete a model', () => page.deleteModel('gpt')],
    ['switch a model', () => page.setModelEnabled('gpt', false)],
  ])('gives the managed text when it is refused to %s', (_name, call) => {
    setUp();
    let key: string | null = null;
    call().subscribe((answer) => (key = answer));
    http.expectOne((request) => request.method !== 'GET').flush(MANAGED_BODY, MANAGED);
    reloads();

    expect(key).toBe(MANAGED_KEY);
  });

  it('counts an imported provider the API refuses as managed elsewhere as failed, not as existing', () => {
    setUp();
    const results: { status: string; errorKey: string | null }[] = [];
    page
      .importProviders([{ providerId: 'groq', providerName: 'Groq', baseUrl: 'https://api.example.com', requiresApiKey: true } as never])
      .subscribe((value) => results.push(value));
    http.expectOne((request) => request.method === 'POST').flush(MANAGED_BODY, MANAGED);
    reloads();

    expect(results.map((result) => [result.status, result.errorKey])).toEqual([['failed', MANAGED_KEY]]);
  });

  it('says the entry was changed meanwhile and loads it again when saving a provider is refused for that', () => {
    setUp();
    let errorKey: string | null = null;
    const form = { providerName: 'x', baseUrl: '', apiVersion: '', apiKey: '', requiresApiKey: false, isEnabled: true, priority: 1 };
    page.saveProvider(OWN, form as never).subscribe((outcome) => (errorKey = outcome.errorKey));
    http.expectOne((request) => request.method === 'PUT').flush({ title: 'llmProviderChanged' }, MANAGED);

    const reloaded = http.match('/api/llm/providers');
    reloaded.forEach((request) => request.flush([SHARED, OWN]));
    reloads();

    expect(reloaded.length).toBe(1);
    expect(errorKey).toBe('ai-settings.provider.error.changed-meanwhile');
  });
});
