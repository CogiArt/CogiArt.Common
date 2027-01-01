// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { readFileSync } from 'fs';
import { dirname, join, resolve } from 'path';
import { fileURLToPath } from 'url';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting, TestRequest } from '@angular/common/http/testing';
import { ChangeDetectionStrategy, Component, Provider, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { By } from '@angular/platform-browser';
import { NgbModal, NgbModalRef } from '@ng-bootstrap/ng-bootstrap';
import type { Mock } from 'vitest';
import { KC_ERROR_HANDLED_BY_APP } from '../../core';
import { LlmSettingsPageService } from '../../llm/page/llm-settings-page.service';
import { APP_HANDLED_BODY, handledByTestApp } from '../../testing/handled-by-app.testing';
import { settle, textOf, typeInto } from '../../testing/dom.testing';
import { kcTestConfig } from '../../testing/kc-test-config.testing';
import { kcTestTranslation, useEnglish } from '../../testing/kc-translation.testing';
import { KcLinkedPictureService } from '../shared/kc-linked-picture.service';
import { KC_OWN_PROOF_ACTION } from '../../auth/own-proof/kc-own-proof-action.token';
import { kcShownSourceCardTitleKey } from '../../core/linked/kc-source-card.state';
import { KC_BACKGROUND_REQUEST } from '../../core/background/kc-background-request.token';
import { KcAppLinkSourceCardComponent } from './kc-app-link-source-card.component';
import { KcSessionEndService, KcUnsavedInputService } from '../../core';
import { SessionStateService } from '../../auth/shared/session-state.service';

const SOURCE_URL = '/api/app-link/source';
const PREVIEW_URL = SOURCE_URL + '/preview';
const APPLY_URL = SOURCE_URL + '/apply';
const REFRESH_URL = SOURCE_URL + '/refresh';
const CODE = 'kc1.THE-ONE-TIME-CODE-0123456789';
const NONE = { state: 0, sourceName: null, sourceAddress: null, lastCheckUtc: null, lastSuccessUtc: null, problem: 0, notes: null };
const PREVIEWING = { ...NONE, state: 'Preview', sourceName: 'Hub', sourceAddress: 'https://hub.example.com', problem: 'None' };
const ACTIVE = { ...PREVIEWING, state: 2, lastCheckUtc: '2026-12-02T10:00:00Z', lastSuccessUtc: '2026-12-02T09:00:00Z' };
const NOTES = {
  providers: [
    { providerId: 'openai', providerName: 'OpenAI', kind: 'Shared', baseUrl: 'https://api.example.com' },
    { providerId: 'mistral', providerName: 'Mistral', kind: 1, baseUrl: null },
    { providerId: 'groq', providerName: 'Groq', kind: 2, baseUrl: null },
  ],
  skippedModels: ['dup-model'],
  switchedOffModels: ['gone-model'],
  onlyAtSource: ['Ollama'],
  addressChanges: [{ providerName: 'OpenAI', oldAddress: 'https://old.example.com', newAddress: 'https://new.example.com', changedUtc: '2026-12-02T10:00:00Z' }],
};
const PREVIEW = { contentTag: 'tag-1', sourceName: 'Hub', sourceAddress: 'https://hub.example.com', notes: NOTES };
const SECOND_FACTOR_URL = '/api/session/second-factor';
const FRESH = { status: 403, statusText: 'Forbidden', headers: { 'X-Kc-Fresh-Sign-In': 'required' } };

@Component({
  selector: 'kc-source-card-host',
  imports: [KcAppLinkSourceCardComponent],
  providers: [LlmSettingsPageService],
  template: '<kc-app-link-source-card />',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
class HostComponent {}

const SOURCE_I18N = resolve(dirname(fileURLToPath(import.meta.url)), '..', 'i18n');

describe('KcAppLinkSourceCardComponent', () => {
  let fixture: ComponentFixture<HostComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;
  let page: LlmSettingsPageService;
  let load: Mock<() => void>;

  const create = async (status: unknown = NONE, extra: Provider[] = []): Promise<void> => {
    TestBed.configureTestingModule({
      imports: [HostComponent],
      providers: [provideHttpClient(), provideHttpClientTesting(), kcTestConfig(), kcTestTranslation(), ...extra],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(HostComponent);
    page = fixture.debugElement.injector.get(LlmSettingsPageService);
    load = vi.fn<() => void>();
    vi.spyOn(page, 'load').mockImplementation(load);
    host = fixture.nativeElement as HTMLElement;
    fixture.detectChanges();
    http.expectOne({ method: 'GET', url: SOURCE_URL }).flush(status as object);
    await settle(fixture);
  };

  const byId = <T extends HTMLElement>(id: string): T => host.querySelector('#' + id) as T;
  const click = async (element: HTMLElement): Promise<void> => {
    element.click();
    await settle(fixture);
  };
  const answer = async (request: TestRequest, body: unknown): Promise<void> => {
    request.flush(body as never);
    await settle(fixture);
  };
  describe('a provider that rests', () => {
    const resting = [{ providerId: 'openai', name: 'OpenAI', host: 'https://moved.example.com' }];

    it('is named with its address, also without a link, and confirming sends exactly that address', async () => {
      await create({ ...NONE, resting });
      expect(byId('kc-app-link-resting').textContent).toContain('https://moved.example.com');

      await click(byId<HTMLButtonElement>('kc-app-link-confirm-openai'));

      const sent = http.expectOne(SOURCE_URL + '/confirm-host');
      expect(sent.request.body).toEqual({ providerId: 'openai', host: 'https://moved.example.com' });
      expect(sent.request.context.get(KC_OWN_PROOF_ACTION)).toMatchObject({
        text: 'auth.proof.action.source-confirm-host',
        target: 'OpenAI',
        host: 'https://moved.example.com',
      });
      await answer(sent, NONE);
      expect(byId('kc-app-link-resting')).toBeNull();
      expect(load).toHaveBeenCalled();
    });
  });

  it.each([
    [true, 'Shared sign-in and settings'],
    [false, 'Settings from another app'],
    [undefined, 'Settings from another app'],
  ])('with signInAtHouse %s is titled %s, also where the AI page names it', async (signInAtHouse, title) => {
    await create(ACTIVE, [{ provide: SessionStateService, useValue: { state: signal({ signInAtHouse }) } }]);
    http.expectOne({ method: 'POST', url: REFRESH_URL }).flush(ACTIVE);
    await settle(fixture);

    expect(textOf(byId('kc-app-link-source-title'))).toBe(title);
    expect(textOf(host)).not.toContain('app-link.source.title');
    expect(kcShownSourceCardTitleKey()).toBe(signInAtHouse === true ? 'app-link.source.title-house' : 'app-link.source.title');

    fixture.destroy();
    expect(kcShownSourceCardTitleKey()).toBeNull();
  });

  describe('in an app that signs in at the house', () => {
    const atHouse: Provider[] = [{ provide: SessionStateService, useValue: { state: signal({ signInAtHouse: true }) } }];
    const createAtHouse = async (status: object): Promise<void> => {
      await create(status, atHouse);
      for (const refresh of http.match({ method: 'POST', url: REFRESH_URL })) refresh.flush(status);
      await settle(fixture);
    };

    it('takes no code while it is not connected, and says who connects it', async () => {
      await createAtHouse(NONE);

      expect(byId('kc-app-link-code-input')).toBeNull();
      expect(textOf(byId('kc-app-link-house-connects'))).toBe(
        'This app is not connected to the shared sign-in yet. The person who set up CogiArt or looks after it has to connect it once.',
      );
    });

    it('says that the ended connection has to be made anew, and takes no code', async () => {
      await createAtHouse({ ...PREVIEWING, state: 'Revoked' });

      expect(byId('kc-app-link-code-input')).toBeNull();
      expect(textOf(byId('kc-app-link-house-connects'))).toContain('was ended');
    });

    it('says who connects it again when the connection does not work any more, and keeps Disconnect', async () => {
      await createAtHouse({ ...ACTIVE, problem: 'ReconnectNeeded' });

      expect(byId('kc-app-link-code-input')).toBeNull();
      expect(textOf(host)).toContain('The connection to Hub has to be set up again, by the person who set up CogiArt or looks after it.');
      expect(byId('kc-app-link-disconnect')).not.toBeNull();
    });

    it('says before Disconnect that nobody can sign in afterwards', async () => {
      await createAtHouse(ACTIVE);
      const configure = mockModal(Promise.reject(new Error('dismissed')));

      await click(byId('kc-app-link-disconnect'));

      expect((configure.mock.calls[0][0] as { messageKey: string }).messageKey).toBe('app-link.source.disconnect-message-house');
    });
  });

  it('keeps the step-up form when confirming an address needs a fresh sign-in, and confirms on the next click', async () => {
    await create({ ...NONE, resting: [{ providerId: 'openai', name: 'OpenAI', host: 'https://moved.example.com' }] });
    await click(byId('kc-app-link-confirm-openai'));
    http.expectOne(SOURCE_URL + '/confirm-host').flush(null, FRESH);
    await settle(fixture);
    await answer(http.expectOne(SECOND_FACTOR_URL), { enrolled: false });

    expect(host.querySelector('kc-step-up-form')).not.toBeNull();
    http.expectNone(SOURCE_URL);

    await click(byId('kc-app-link-confirm-openai'));
    const second = http.expectOne(SOURCE_URL + '/confirm-host');
    expect(second.request.body).toEqual({ providerId: 'openai', host: 'https://moved.example.com' });
    await answer(second, NONE);

    expect(host.querySelector('kc-step-up-form')).toBeNull();
    expect(host.querySelector('#kc-app-link-confirm-openai')).toBeNull();
  });

  const createPreview = async (): Promise<void> => {
    await create(PREVIEWING);
    await answer(http.expectOne(REFRESH_URL), PREVIEWING);
    await answer(http.expectOne(PREVIEW_URL), PREVIEW);
  };
  const createActive = async (status: unknown = { ...ACTIVE, notes: NOTES }): Promise<void> => {
    await create(status);
    await answer(http.expectOne(REFRESH_URL), status);
  };
  const connect = async (code: string): Promise<TestRequest> => {
    typeInto(byId<HTMLInputElement>('kc-app-link-code-input'), code);
    await click(byId('kc-app-link-connect'));
    return http.expectOne({ method: 'POST', url: SOURCE_URL });
  };
  const mockModal = (result: Promise<unknown>) => {
    const configure = vi.fn();
    vi.spyOn(TestBed.inject(NgbModal), 'open').mockReturnValue({ componentInstance: { configure }, result, dismiss: vi.fn() } as unknown as NgbModalRef);
    return configure;
  };

  afterEach(() => {
    http.verify();
    TestBed.resetTestingModule();
  });

  describe('shared settings', () => {
    it('hands the address of the copy to the frame', async () => {
      await createActive({ ...ACTIVE, pictureVersion: 'v1' });

      expect(TestBed.inject(KcLinkedPictureService).url()).toBe('/api/app-link/source/picture?v=v1');
      expect(byId('kc-app-link-missing-sections')).toBeNull();
    });

    it('names the source for settings it may not fetch, where the owner ticks them', async () => {
      await createActive({ ...ACTIVE, missingSections: ['profile'] });

      expect(textOf(byId('kc-app-link-missing-sections'))).toContain('Hub');
    });
  });

  describe('not linked', () => {
    it('offers the code field as a secret and asks no refresh or preview', async () => {
      await create();

      const input = byId<HTMLInputElement>('kc-app-link-code-input');
      expect(input.type).toBe('password');
      expect(input.getAttribute('autocomplete')).toBe('new-password');
    });

    it('sends the code in the body only, clears the field at once and shows the preview', async () => {
      await create();

      const post = await connect('  ' + CODE + ' ');

      expect(post.request.body).toEqual({ code: CODE });
      expect(post.request.urlWithParams).not.toContain(CODE);
      expect(byId<HTMLInputElement>('kc-app-link-code-input').value).toBe('');
      await answer(post, PREVIEWING);
      await answer(http.expectOne(PREVIEW_URL), PREVIEW);
      expect(host.innerHTML).not.toContain(CODE);
      expect(byId('kc-app-link-apply')).not.toBeNull();
    });

    it('sends nothing for an empty field and asks for the code', async () => {
      await create();

      await click(byId('kc-app-link-connect'));

      expect(textOf(byId('kc-app-link-error'))).toContain('Paste the code');
    });

    it('shows a refused code by its problem title', async () => {
      await create();
      const post = await connect(CODE);

      post.flush({ title: 'appLinkCodeRefused' }, { status: 409, statusText: 'Conflict' });
      await settle(fixture);

      expect(textOf(byId('kc-app-link-error'))).toContain('new one');
    });
  });

  describe('preview', () => {
    it('says per provider what Use these does, and what stays or is left out', async () => {
      await createPreview();

      const text = textOf(host);
      expect(text).toContain('OpenAI: will be shared');
      expect(text).toContain('Mistral: replaces the key stored here');
      expect(text).toContain('Groq: only stored here, enter it in Hub to share it');
      expect(text).toContain('Ollama');
      expect(text).toContain('dup-model');
      expect(text).toContain('gone-model');
      expect(text).toContain('https://new.example.com');
    });

    it('shows the address of the source next to the name the source chose itself', async () => {
      await create(PREVIEWING);
      await answer(http.expectOne(REFRESH_URL), PREVIEWING);
      await answer(http.expectOne(PREVIEW_URL), { ...PREVIEW, sourceAddress: 'https://other.example.com' });

      expect(textOf(byId('kc-app-link-preview-source'))).toContain('Hub');
      expect(textOf(byId('kc-app-link-preview-source'))).toContain('https://other.example.com');
    });

    it('applies with the content tag of the preview, names the source to the AI page and reloads the lists', async () => {
      await createPreview();

      await click(byId('kc-app-link-apply'));
      const post = http.expectOne(APPLY_URL);
      expect(post.request.body).toEqual({ contentTag: 'tag-1' });
      await answer(post, ACTIVE);

      expect(load).toHaveBeenCalled();
      expect(page.managedSource()).toEqual({ name: 'Hub', address: 'https://hub.example.com' });
      expect(byId('kc-app-link-apply')).toBeNull();
    });

    it('fetches the preview again when it is outdated and says so', async () => {
      await createPreview();
      await click(byId('kc-app-link-apply'));

      http.expectOne(APPLY_URL).flush({ title: 'appLinkPreviewOutdated' }, { status: 409, statusText: 'Conflict' });
      await settle(fixture);
      await answer(http.expectOne(PREVIEW_URL), { ...PREVIEW, contentTag: 'tag-2' });

      expect(textOf(byId('kc-app-link-error'))).toContain('changed');
      await click(byId('kc-app-link-apply'));
      expect(http.expectOne(APPLY_URL).request.body).toEqual({ contentTag: 'tag-2' });
    });

    it('offers to try again when the preview could not be loaded', async () => {
      await create(PREVIEWING);
      await answer(http.expectOne(REFRESH_URL), PREVIEWING);
      http.expectOne(PREVIEW_URL).flush({ title: 'appLinkSourceUnreachable' }, { status: 502, statusText: 'x' });
      await settle(fixture);

      await click(byId('kc-app-link-preview-reload'));

      await answer(http.expectOne(PREVIEW_URL), PREVIEW);
      expect(byId('kc-app-link-apply')).not.toBeNull();
      expect(textOf(byId('kc-app-link-error'))).toBe('');
    });

    it('reads the state again when the source has disconnected meanwhile', async () => {
      await createPreview();
      await click(byId('kc-app-link-apply'));

      http.expectOne(APPLY_URL).flush({ title: 'appLinkNotConnected' }, { status: 409, statusText: 'Conflict' });
      await settle(fixture);
      await answer(http.expectOne({ method: 'GET', url: SOURCE_URL }), { ...NONE, state: 'Revoked', sourceName: 'Hub' });

      expect(textOf(host)).toContain('Hub ended the connection');
      expect(byId('kc-app-link-code-input')).not.toBeNull();
      expect(load).toHaveBeenCalled();
    });
  });

  describe('active', () => {
    it('refreshes when the page opens, shows the source as a safe link, the times and what needs attention', async () => {
      await createActive();

      const link = byId<HTMLAnchorElement>('kc-app-link-source-link');
      expect(link.getAttribute('href')).toBe('https://hub.example.com');
      expect(link.getAttribute('rel')).toContain('noopener');
      expect(link.getAttribute('target')).toBe('_blank');
      expect(textOf(host)).toContain('Last check');
      expect(textOf(host)).toContain('Groq: only stored here');
      expect(textOf(host)).not.toContain('OpenAI: will be shared');
      expect(textOf(host)).toContain('https://old.example.com');
      expect(page.managedSource()?.name).toBe('Hub');
      expect(load).toHaveBeenCalled();
    });

    it('says which default model applies from the source', async () => {
      await createActive({ ...ACTIVE, notes: { ...NOTES, defaultNow: 'Big Model' } });

      expect(textOf(host)).toContain('Big Model');
      expect(byId('kc-app-link-default-question')).toBeNull();
    });

    it.each([
      ['kc-app-link-default-adopt', true],
      ['kc-app-link-default-keep', false],
    ])('asks before a local default is replaced and sends the answer of %s', async (button, adopt) => {
      const defaultQuestion = { modelId: 'big', name: 'Big Model', ownName: 'Home Model', provider: 'Big Cloud', host: 'ai.example.com' };
      await createActive({ ...ACTIVE, notes: { ...NOTES, defaultQuestion } });
      const question = textOf(byId('kc-app-link-default-question'));
      expect(question).toContain('Big Model (Big Cloud)');
      expect(textOf(host.querySelector('#kc-app-link-default-question .cloud-host'))).toBe('ai.example.com');
      expect(question).toContain('Here it has been «Home Model» so far.');
      expect(question).not.toContain('local');
      expect(question).not.toContain('internet');
      expect(textOf(byId('kc-app-link-default-keep'))).toBe('Keep the current one');
      load.mockClear();

      await click(byId(button));
      const post = http.expectOne({ method: 'POST', url: SOURCE_URL + '/default' });
      expect(post.request.body).toEqual({ modelId: 'big', provider: 'Big Cloud', host: 'ai.example.com', adopt });
      await answer(post, { ...ACTIVE, notes: NOTES });

      expect(byId('kc-app-link-default-question')).toBeNull();
      expect(load).toHaveBeenCalled();
    });

    it('offers to choose oneself, not to keep the own model, when that one cannot be used', async () => {
      const defaultQuestion = { modelId: 'big', name: 'Big Model', ownName: 'Home Model', ownOff: true };
      await createActive({ ...ACTIVE, notes: { ...NOTES, defaultQuestion, defaultInCloud: true } });

      const question = textOf(byId('kc-app-link-default-question'));
      expect(question).toContain('Your own default model «Home Model» cannot be used at the moment');
      expect(question).toContain('runs at a service on the internet');
      expect(question).not.toContain('local');
      expect(textOf(byId('kc-app-link-default-keep'))).toBe('Choose myself');
    });

    it('says beside the question that the offered model runs on the internet', async () => {
      const defaultQuestion = { modelId: 'big', name: 'Big Model', ownName: 'Home Model', provider: 'Big Cloud', host: 'ai.example.com' };
      await createActive({ ...ACTIVE, notes: { ...NOTES, defaultQuestion, defaultInCloud: true } });

      expect(textOf(byId('kc-app-link-default-question'))).toContain('runs at a service on the internet');
    });

    it('says in the preview that a cloud default model runs on the internet', async () => {
      await create(PREVIEWING);
      await answer(http.expectOne(REFRESH_URL), PREVIEWING);
      await answer(http.expectOne(PREVIEW_URL), { ...PREVIEW, notes: { ...NOTES, defaultNow: 'Big Model', defaultInCloud: true } });

      expect(textOf(byId('kc-app-link-preview-cloud'))).toContain('internet');
    });

    it('says nothing of the internet for a local default model', async () => {
      await createPreview();

      expect(byId('kc-app-link-preview-cloud')).toBeNull();
    });

    it('says before Use these that speech follows the source and audio may go to its service', async () => {
      await createPreview();

      expect(textOf(byId('kc-app-link-preview-speech'))).toContain('audio');
    });

    it('marks the check on opening as a background request', async () => {
      await create(ACTIVE);
      const asked = http.expectOne(REFRESH_URL);

      expect(asked.request.context.get(KC_BACKGROUND_REQUEST)).toBe(true);
      await answer(asked, ACTIVE);
    });

    it('keeps checking the source a quiet button, so a card never shows two filled ones for it', async () => {
      await createActive();

      expect(byId('kc-app-link-refresh').classList).toContain('btn-secondary');
      expect(byId('kc-app-link-refresh').classList).not.toContain('btn-primary');
    });

    it('does not link an address that is not http or https', async () => {
      await createActive({ ...ACTIVE, sourceAddress: 'javascript:alert(1)' });

      expect(byId('kc-app-link-source-link')).toBeNull();
    });

    it('asks the source again on Refresh and reloads the lists', async () => {
      await createActive();
      load.mockClear();

      await click(byId('kc-app-link-refresh'));
      const asked = http.expectOne(REFRESH_URL);
      expect(asked.request.context.get(KC_BACKGROUND_REQUEST)).toBe(false);
      await answer(asked, { ...ACTIVE, problem: 'Unreachable' });

      expect(textOf(host)).toContain('could not be reached');
      expect(load).toHaveBeenCalled();
    });

    it('offers a direct reconnect with a new code, beside Disconnect', async () => {
      await createActive({ ...ACTIVE, problem: 4 });

      expect(textOf(host)).toContain('connect again with a new code');
      expect(byId('kc-app-link-refresh')).toBeNull();
      expect(byId('kc-app-link-disconnect')).not.toBeNull();
      const post = await connect(CODE);
      expect(post.request.body).toEqual({ code: CODE });
      await answer(post, PREVIEWING);
      await answer(http.expectOne(PREVIEW_URL), PREVIEW);
      expect(byId('kc-app-link-apply')).not.toBeNull();
    });

    it('says so when the API refuses a direct reconnect, and stays usable', async () => {
      await createActive({ ...ACTIVE, problem: 'ReconnectNeeded' });
      const post = await connect(CODE);

      post.flush({ title: 'appLinkAlreadyConnected' }, { status: 409, statusText: 'Conflict' });
      await settle(fixture);
      await answer(http.expectOne({ method: 'GET', url: SOURCE_URL }), { ...ACTIVE, problem: 'ReconnectNeeded' });

      expect(textOf(byId('kc-app-link-error'))).toContain('Disconnect it first');
      expect(byId('kc-app-link-disconnect')).not.toBeNull();
    });

    it('hints at entries that wait for a confirmation and opens the preview from there', async () => {
      const waiting = { ...ACTIVE, notes: { providers: [{ providerId: 'mistral', providerName: 'Mistral', kind: 'AwaitsConfirmation' }] } };
      await createActive(waiting);

      expect(textOf(host)).toContain('Mistral: already entered here');
      expect(byId('kc-app-link-apply')).toBeNull();
      await click(byId('kc-app-link-show-preview'));
      await answer(http.expectOne(PREVIEW_URL), PREVIEW);

      expect(textOf(host)).toContain('Mistral: replaces the key stored here');
      await click(byId('kc-app-link-apply'));
      const post = http.expectOne(APPLY_URL);
      expect(post.request.body).toEqual({ contentTag: 'tag-1' });
      await answer(post, ACTIVE);
      expect(byId('kc-app-link-apply')).toBeNull();
      expect(byId('kc-app-link-show-preview')).toBeNull();
    });

    it('offers no preview button while nothing waits', async () => {
      await createActive();

      expect(byId('kc-app-link-show-preview')).toBeNull();
    });

    it('disconnects only after a question, then forgets the source and reloads', async () => {
      await createActive();
      const configure = mockModal(Promise.resolve(true));
      load.mockClear();

      await click(byId('kc-app-link-disconnect'));

      expect((configure.mock.calls[0][0] as { messageKey: string }).messageKey).toBe('app-link.source.disconnect-message');
      http.expectOne({ method: 'DELETE', url: SOURCE_URL }).flush(null, { status: 204, statusText: 'No Content' });
      await settle(fixture);
      await answer(http.expectOne({ method: 'GET', url: SOURCE_URL }), NONE);
      expect(page.managedSource()).toBeNull();
      expect(load).toHaveBeenCalled();
      expect(byId('kc-app-link-code-input')).not.toBeNull();
    });
  });

  describe('fresh sign-in', () => {
    it('offers the step-up form when connecting asks for it, and shows the code nowhere', async () => {
      await create();
      (await connect(CODE)).flush(null, FRESH);
      await settle(fixture);
      await answer(http.expectOne(SECOND_FACTOR_URL), { totpEnabled: true });

      expect(byId('kc-step-up')).not.toBeNull();
      expect(byId('kc-step-up-code')).not.toBeNull();
      expect(byId<HTMLInputElement>('kc-app-link-code-input').value).toBe('');
      expect(host.innerHTML).not.toContain(CODE);
    });

    it('takes over the default model of the source by itself once confirmed', async () => {
      const defaultQuestion = { modelId: 'big', name: 'Big Model', ownName: 'Home Model', provider: 'Big Cloud', host: 'ai.example.com' };
      await createActive({ ...ACTIVE, notes: { ...NOTES, defaultQuestion } });
      await click(byId('kc-app-link-default-adopt'));
      http.expectOne({ method: 'POST', url: SOURCE_URL + '/default' }).flush(null, FRESH);
      await settle(fixture);
      await answer(http.expectOne(SECOND_FACTOR_URL), { totpEnabled: false });
      typeInto(byId<HTMLInputElement>('kc-step-up-password'), 'secret');
      await click(byId('kc-step-up-submit'));
      await answer(http.expectOne('/api/session/step-up'), null);

      const repeated = http.expectOne({ method: 'POST', url: SOURCE_URL + '/default' });
      expect(repeated.request.body).toEqual({ modelId: 'big', provider: 'Big Cloud', host: 'ai.example.com', adopt: true });
      await answer(repeated, { ...ACTIVE, notes: NOTES });
      expect(byId('kc-app-link-default-question')).toBeNull();
    });

    it('closes the form once confirmed and asks to repeat the action', async () => {
      await createPreview();
      await click(byId('kc-app-link-apply'));
      http.expectOne(APPLY_URL).flush(null, FRESH);
      await settle(fixture);
      await answer(http.expectOne(SECOND_FACTOR_URL), { totpEnabled: false });
      typeInto(byId<HTMLInputElement>('kc-step-up-password'), 'secret');
      await click(byId('kc-step-up-submit'));
      await answer(http.expectOne('/api/session/step-up'), null);

      expect(byId('kc-step-up')).toBeNull();
      expect(textOf(byId('kc-app-link-error'))).toBe('Confirmed. Now run the action once more.');
      expect(byId('kc-app-link-apply')).not.toBeNull();
    });

    it('shows only the text in an app without the sign-in of the library', async () => {
      await create();
      (await connect(CODE)).flush(null, FRESH);
      await settle(fixture);
      http.expectOne(SECOND_FACTOR_URL).flush(null, { status: 404, statusText: 'Not Found' });
      await settle(fixture);

      expect(byId('kc-step-up')).toBeNull();
      expect(textOf(byId('kc-app-link-error'))).not.toBe('');
    });
  });

  describe('the code over a step-up', () => {
    const NEW_CODE = 'kc1.ANOTHER-CODE-9876543210';
    const heldCode = (): unknown =>
      (fixture.debugElement.query(By.directive(KcAppLinkSourceCardComponent)).componentInstance as unknown as { heldCode: () => unknown }).heldCode();
    const askForStepUp = async (post: TestRequest, secondFactor: unknown = { totpEnabled: false }): Promise<void> => {
      post.flush(null, FRESH);
      await settle(fixture);
      await answer(http.expectOne(SECOND_FACTOR_URL), secondFactor);
    };
    const confirmStepUp = async (): Promise<void> => {
      typeInto(byId<HTMLInputElement>('kc-step-up-password'), 'secret');
      await click(byId('kc-step-up-submit'));
      await answer(http.expectOne('/api/session/step-up'), null);
    };
    const repeated = (): TestRequest => http.expectOne({ method: 'POST', url: SOURCE_URL });

    it('lets the held code and the step go when the person signs out', async () => {
      await create();
      await askForStepUp(await connect(CODE));
      expect(heldCode()).toBe(CODE);

      TestBed.inject(KcSessionEndService).leave();
      await settle(fixture);

      expect(heldCode()).toBeNull();
      expect(byId('kc-step-up-password')).toBeNull();
      expect(TestBed.inject(KcUnsavedInputService).hasUnsavedInput()).toBe(false);
    });

    it('connects with the same code once the owner is confirmed, without pasting it again', async () => {
      await create();
      await askForStepUp(await connect(CODE));
      expect(byId<HTMLInputElement>('kc-app-link-code-input').value).toBe('');

      await confirmStepUp();
      const post = repeated();

      expect(post.request.body).toEqual({ code: CODE });
      expect(post.request.urlWithParams).not.toContain(CODE);
      expect(host.innerHTML).not.toContain(CODE);
      await answer(post, PREVIEWING);
      await answer(http.expectOne(PREVIEW_URL), PREVIEW);
      expect(byId('kc-app-link-apply')).not.toBeNull();
      expect(heldCode()).toBeNull();
    });

    it('keeps the code while a wrong password is answered', async () => {
      await create();
      await askForStepUp(await connect(CODE));
      typeInto(byId<HTMLInputElement>('kc-step-up-password'), 'wrong');
      await click(byId('kc-step-up-submit'));
      http.expectOne('/api/session/step-up').flush(null, { status: 401, statusText: 'x' });
      await settle(fixture);

      await confirmStepUp();

      const post = repeated();
      expect(post.request.body).toEqual({ code: CODE });
      await answer(post, PREVIEWING);
      await answer(http.expectOne(PREVIEW_URL), PREVIEW);
    });

    it('keeps the code when the repeat asks for a fresh sign-in once more', async () => {
      await create();
      await askForStepUp(await connect(CODE));
      await confirmStepUp();
      await askForStepUp(repeated());

      await confirmStepUp();

      const post = repeated();
      expect(post.request.body).toEqual({ code: CODE });
      await answer(post, PREVIEWING);
      await answer(http.expectOne(PREVIEW_URL), PREVIEW);
    });

    it('drops the code when the repeat is refused', async () => {
      await create();
      await askForStepUp(await connect(CODE));
      await confirmStepUp();

      repeated().flush({ title: 'appLinkCodeRefused' }, { status: 409, statusText: 'Conflict' });
      await settle(fixture);

      expect(heldCode()).toBeNull();
      expect(textOf(byId('kc-app-link-error'))).toContain('new one');
    });

    it('drops the code at once on a refusal that asks for no step-up', async () => {
      await create();
      (await connect(CODE)).flush({ title: 'appLinkCodeRefused' }, { status: 409, statusText: 'Conflict' });
      await settle(fixture);

      expect(heldCode()).toBeNull();
    });

    it('drops the code when the app answers the refusal itself', async () => {
      await create(NONE, [{ provide: KC_ERROR_HANDLED_BY_APP, useValue: handledByTestApp }]);
      (await connect(CODE)).flush(APP_HANDLED_BODY, FRESH);
      await settle(fixture);

      expect(heldCode()).toBeNull();
    });

    it('drops the code when no step-up form can be offered', async () => {
      await create();
      (await connect(CODE)).flush(null, FRESH);
      await settle(fixture);
      http.expectOne(SECOND_FACTOR_URL).flush(null, { status: 404, statusText: 'Not Found' });
      await settle(fixture);

      expect(heldCode()).toBeNull();
    });

    it('drops the code and closes the form on Cancel', async () => {
      await create();
      await askForStepUp(await connect(CODE));

      await click(byId('kc-app-link-connect-cancel'));

      expect(byId('kc-step-up')).toBeNull();
      expect(byId('kc-app-link-connect-cancel')).toBeNull();
      expect(textOf(byId('kc-app-link-error'))).toBe('');
      expect(heldCode()).toBeNull();
    });

    it('sends only the newer code after a second paste', async () => {
      await create();
      await askForStepUp(await connect(CODE));
      await askForStepUp(await connect(NEW_CODE));

      await confirmStepUp();

      const post = repeated();
      expect(post.request.body).toEqual({ code: NEW_CODE });
      await answer(post, PREVIEWING);
      await answer(http.expectOne(PREVIEW_URL), PREVIEW);
    });

    it('drops the code and closes the form on Disconnect', async () => {
      await createActive({ ...ACTIVE, problem: 'ReconnectNeeded' });
      await askForStepUp(await connect(CODE));
      mockModal(Promise.resolve(true));

      await click(byId('kc-app-link-disconnect'));

      expect(byId('kc-step-up')).toBeNull();
      expect(heldCode()).toBeNull();
      http.expectOne({ method: 'DELETE', url: SOURCE_URL }).flush(null, { status: 204, statusText: 'No Content' });
      await settle(fixture);
      await answer(http.expectOne({ method: 'GET', url: SOURCE_URL }), NONE);
    });

    it('drops the code with the card', async () => {
      await create();
      await askForStepUp(await connect(CODE));
      const card = fixture.debugElement.query(By.directive(KcAppLinkSourceCardComponent)).componentInstance as unknown as {
        heldCode: () => unknown;
      };

      fixture.destroy();

      expect(card.heldCode()).toBeNull();
    });

    it('offers no Cancel for a step-up of Use these', async () => {
      await createPreview();
      await click(byId('kc-app-link-apply'));
      await askForStepUp(http.expectOne(APPLY_URL));

      expect(byId('kc-app-link-connect-cancel')).toBeNull();
    });
  });

  describe('labels and hints', () => {
    it('says "Connected to" before anything is taken over', async () => {
      await createPreview();

      expect(textOf(byId('kc-app-link-source-link'))).toBe('Connected to Hub');
    });

    it('hints to remove the old entry at the source after connecting again', async () => {
      await createActive({ ...ACTIVE, problem: 'ReconnectNeeded' });
      expect(byId('kc-app-link-old-entry')).toBeNull();

      (await connect(CODE)).flush(PREVIEWING);
      await settle(fixture);
      await answer(http.expectOne(PREVIEW_URL), PREVIEW);

      expect(textOf(byId('kc-app-link-old-entry'))).toContain('Hub');
    });

    it('gives no such hint after a first connect', async () => {
      await create();
      (await connect(CODE)).flush(PREVIEWING);
      await settle(fixture);
      await answer(http.expectOne(PREVIEW_URL), PREVIEW);

      expect(byId('kc-app-link-old-entry')).toBeNull();
    });

    it('labels the two times and leaves out the one that is not there yet', async () => {
      await createActive({ ...ACTIVE, lastSuccessUtc: null });

      expect(textOf(host)).toContain('Last checked');
      expect(textOf(host)).not.toContain('Last successful check');
    });
  });

  it('works without the AI page of the library', async () => {
    TestBed.configureTestingModule({
      imports: [KcAppLinkSourceCardComponent],
      providers: [provideHttpClient(), provideHttpClientTesting(), kcTestConfig(), kcTestTranslation()],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    const alone = TestBed.createComponent(KcAppLinkSourceCardComponent);
    alone.detectChanges();
    http.expectOne({ method: 'GET', url: SOURCE_URL }).flush(NONE);
  });

  describe('focus after a command of the card', () => {
    const focused = (): Element | null => document.activeElement;
    const press = async (id: string): Promise<void> => {
      byId(id).focus();
      await click(byId(id));
    };

    it('takes no focus when the card loads', async () => {
      await createPreview();

      expect(focused()).toBe(document.body);
    });

    it('goes to Apply after connecting and to Refresh after applying', async () => {
      await create();
      typeInto(byId<HTMLInputElement>('kc-app-link-code-input'), CODE);
      await press('kc-app-link-connect');
      await answer(http.expectOne({ method: 'POST', url: SOURCE_URL }), PREVIEWING);
      await answer(http.expectOne(PREVIEW_URL), PREVIEW);
      expect(focused()).toBe(byId('kc-app-link-apply'));

      await click(byId('kc-app-link-apply'));
      await answer(http.expectOne(APPLY_URL), ACTIVE);

      expect(focused()).toBe(byId('kc-app-link-refresh'));
    });

    it('goes to the code field after disconnecting', async () => {
      await createActive();
      mockModal(Promise.resolve(true));

      await press('kc-app-link-disconnect');
      http.expectOne({ method: 'DELETE', url: SOURCE_URL }).flush(null, { status: 204, statusText: 'No Content' });
      await settle(fixture);
      await answer(http.expectOne({ method: 'GET', url: SOURCE_URL }), NONE);

      expect(focused()).toBe(byId('kc-app-link-code-input'));
    });

    it('goes back to the code field when the step-up is cancelled', async () => {
      await create();
      (await connect(CODE)).flush(null, FRESH);
      await settle(fixture);
      await answer(http.expectOne(SECOND_FACTOR_URL), { totpEnabled: false });

      await press('kc-app-link-connect-cancel');

      expect(focused()).toBe(byId('kc-app-link-code-input'));
    });

    it('goes to Apply when a step-up for it is confirmed', async () => {
      await createPreview();
      await press('kc-app-link-apply');
      http.expectOne(APPLY_URL).flush(null, FRESH);
      await settle(fixture);
      await answer(http.expectOne(SECOND_FACTOR_URL), { totpEnabled: false });
      typeInto(byId<HTMLInputElement>('kc-step-up-password'), 'secret');

      await press('kc-step-up-submit');
      await answer(http.expectOne('/api/session/step-up'), null);

      expect(focused()).toBe(byId('kc-app-link-apply'));
    });
  });


  describe('unsaved input', () => {
    const unsaved = (): boolean => TestBed.inject(KcUnsavedInputService).hasUnsavedInput();
    const once = (): boolean => TestBed.inject(KcUnsavedInputService).hasOnceValue();

    it('lets a typed code go when the person signs out', async () => {
      await create();
      typeInto(byId<HTMLInputElement>('kc-app-link-code-input'), 'abc-123');

      TestBed.inject(KcSessionEndService).leave();

      expect(unsaved()).toBe(false);
      expect(byId<HTMLInputElement>('kc-app-link-code-input').value).toBe('');
    });

    it('reports a typed code and the code held while it is sent', async () => {
      await create();
      expect(unsaved()).toBe(false);
      typeInto(byId<HTMLInputElement>('kc-app-link-code-input'), 'abc-123');
      expect(unsaved()).toBe(true);
      expect(once()).toBe(false);

      await click(byId('kc-app-link-connect'));
      const request = http.expectOne({ method: 'POST', url: SOURCE_URL });
      expect(unsaved()).toBe(true);

      request.flush(null, { status: 400, statusText: 'x' });
      await settle(fixture);
      expect(unsaved()).toBe(false);
    });
  });

  describe('disconnecting', () => {
    const unsaved = (): boolean => TestBed.inject(KcUnsavedInputService).hasUnsavedInput();
    const disconnect = async (body: object | null, status: number): Promise<void> => {
      await click(byId('kc-app-link-disconnect'));
      http.expectOne({ method: 'DELETE', url: SOURCE_URL }).flush(body, { status, statusText: 'x' });
      await settle(fixture);
      await answer(http.expectOne({ method: 'GET', url: SOURCE_URL }), NONE);
    };

    it('asks to remove this app at the source when the source could not be told', async () => {
      await createActive();
      mockModal(Promise.resolve(true));

      await disconnect({ stillListedAtSource: true }, 200);

      expect(textOf(byId('kc-app-link-remove-at-source'))).toBe('Remove this app in Hub: it is still in its list of connected apps.');
    });

    it('says nothing when the source was told', async () => {
      await createActive();
      mockModal(Promise.resolve(true));

      await disconnect(null, 204);

      expect(byId('kc-app-link-remove-at-source')).toBeNull();
    });

    it('forgets a typed code when the source no longer knows the link', async () => {
      const reconnect = { ...ACTIVE, problem: 'ReconnectNeeded' };
      await create(reconnect);
      await answer(http.expectOne(REFRESH_URL), reconnect);
      mockModal(Promise.resolve(true));
      typeInto(byId<HTMLInputElement>('kc-app-link-code-input'), 'abc-123');

      await disconnect({}, 404);

      expect(unsaved()).toBe(false);
    });

    it('forgets that a code was typed', async () => {
      const reconnect = { ...ACTIVE, problem: 'ReconnectNeeded' };
      await create(reconnect);
      await answer(http.expectOne(REFRESH_URL), reconnect);
      mockModal(Promise.resolve(true));
      typeInto(byId<HTMLInputElement>('kc-app-link-code-input'), 'abc-123');
      expect(unsaved()).toBe(true);

      await disconnect(null, 204);

      expect(unsaved()).toBe(false);
      expect(byId<HTMLInputElement>('kc-app-link-code-input').value).toBe('');
    });
  });

  describe('a source no provider was taken over from yet', () => {
    const KEPT = { ...NOTES, providers: [], keptUntilShared: ['OpenAI', 'Groq'] };
    const SENTENCE =
      'This app has not taken over an AI provider from Hub over this connection yet. The following stay in use here, with their keys: OpenAI, Groq. As soon as it takes one over, the providers of Hub replace them.';

    it('is said while the link is active', async () => {
      await create({ ...ACTIVE, notes: KEPT });
      await answer(http.expectOne(REFRESH_URL), { ...ACTIVE, notes: KEPT });

      expect(textOf(host.querySelector('.kept-until-shared') as HTMLElement)).toBe(SENTENCE);
    });

    it('is said in the preview', async () => {
      await create(PREVIEWING);
      await answer(http.expectOne(REFRESH_URL), PREVIEWING);
      await answer(http.expectOne(PREVIEW_URL), { ...PREVIEW, notes: KEPT });

      expect(textOf(host.querySelector('.kept-until-shared') as HTMLElement)).toBe(SENTENCE);
    });

    it('is said instead of deleted keys when that source ends the connection', async () => {
      await create({ ...PREVIEWING, state: 'Revoked', notes: { keptUntilShared: ['OpenAI', 'Groq'] } });

      expect(textOf(host)).toContain(
        'Hub ended the connection. This app had not taken over an AI provider over it. The following stay in use here, with their keys: OpenAI, Groq.',
      );
      expect(textOf(host)).not.toContain('were deleted');
    });

    it('is not said once a provider was taken over', async () => {
      await create({ ...ACTIVE, notes: NOTES });
      await answer(http.expectOne(REFRESH_URL), { ...ACTIVE, notes: NOTES });

      expect(host.querySelector('.kept-until-shared')).toBeNull();
    });
  });

  it.each([
    ['de', 'samt Schlüssel'],
    ['en', 'with their keys'],
    ['fr', 'avec leurs clés'],
    ['it', 'con le loro chiavi'],
  ])('says in %s that the entries stay with their keys', (language, words) => {
    const texts = JSON.parse(readFileSync(join(SOURCE_I18N, `${language}.json`), 'utf8')) as Record<string, string>;

    expect(texts['app-link.source.disconnect-message']).toContain(words);
    expect(texts['app-link.source.disconnect-message-house'].startsWith(texts['app-link.source.disconnect-message'])).toBe(true);
  });
});
