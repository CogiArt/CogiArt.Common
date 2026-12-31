// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { NgbModal, NgbModalRef } from '@ng-bootstrap/ng-bootstrap';
import type { Mock } from 'vitest';
import { isRecoveryRestricted } from '../../core';
import { KcConfirmDialogComponent } from '../../core/dialog';
import { settle, textOf, typeInto } from '../../testing/dom.testing';
import { kcTestConfig } from '../../testing/kc-test-config.testing';
import { kcTestTranslation, useEnglish } from '../../testing/kc-translation.testing';
import { McpSettings } from '../shared/mcp-settings.interface';
import { McpToken } from '../shared/mcp-token.interface';
import { KC_MCP_PUBLIC_BASE_URL } from '../shared/mcp-tokens';
import { KcMcpTokenCardComponent } from './kc-mcp-token-card.component';
import { KcUnsavedInputService } from '../../core';

const SETTINGS_URL = '/api/mcp/settings';
const TOKENS_URL = '/api/mcp/tokens';
const BASE_URL = 'https://app.example.org';
const SECRET = 'kcm_THE-FULL-SECRET-ONLY-SHOWN-ONCE-9f8e7d6c';
const ID = '6f1c2b8e-1d2a-4c55-9a7e-0b1f2e3d4c5a';
const SETTINGS: McpSettings = {
  route: '/mcp',
  serverName: 'demo-server',
  tokenPrefix: 'kcm_',
  scopes: ['read', 'write'],
  defaultScope: 'read',
  tokenLifetimeDays: 90,
  maxActiveTokensPerOwner: 5,
};
const NO_SCOPES: McpSettings = { ...SETTINGS, scopes: [], defaultScope: null };
const CONFIRM_WRITE: McpSettings = { ...SETTINGS, confirmScopes: ['write'], callCountWindowDays: 30 };
const ACTIVE: McpToken = {
  id: ID,
  label: 'Laptop',
  prefix: 'kcm_ab',
  displaySuffix: 'wxyz',
  scope: 'read',
  state: 'Active',
  createdUtc: '2026-12-01T10:00:00Z',
  expiresUtc: '2027-03-01T10:00:00Z',
  lastUsedUtc: null,
  revokedUtc: null,
};
const REVOKED: McpToken = { ...ACTIVE, id: 'other', label: 'Old', state: 'Revoked', revokedUtc: '2026-12-02T10:00:00Z', lastUsedUtc: '2026-12-02T09:00:00Z' };
const CREATED = { id: 'new', label: 'Phone', prefix: 'kcm_cd', displaySuffix: '1234', scope: 'read', createdUtc: 'a', expiresUtc: 'b', token: SECRET };

describe('KcMcpTokenCardComponent', () => {
  let fixture: ComponentFixture<KcMcpTokenCardComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;
  let notifier: { error: Mock<(textKey: string) => void>; success: Mock<(textKey: string) => void> };
  let writeText: Mock<(text: string) => Promise<void>>;

  const create = async (
    settings: McpSettings = SETTINGS,
    tokens: readonly McpToken[] = [ACTIVE, REVOKED],
    baseUrl: string = BASE_URL,
    showSnippets?: boolean,
    errorHandledByApp?: (error: unknown) => boolean,
  ): Promise<void> => {
    notifier = { error: vi.fn<(textKey: string) => void>(), success: vi.fn<(textKey: string) => void>() };
    writeText = vi.fn<(text: string) => Promise<void>>().mockResolvedValue(undefined);
    Object.defineProperty(navigator, 'clipboard', { value: { writeText }, configurable: true });
    TestBed.configureTestingModule({
      imports: [KcMcpTokenCardComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        kcTestConfig(errorHandledByApp ? { notifier, errorHandledByApp } : { notifier }),
        kcTestTranslation(),
        { provide: KC_MCP_PUBLIC_BASE_URL, useValue: baseUrl },
      ],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(KcMcpTokenCardComponent);
    if (showSnippets !== undefined) fixture.componentRef.setInput('showSnippets', showSnippets);
    host = fixture.nativeElement as HTMLElement;
    await settle(fixture);
    http.expectOne(SETTINGS_URL).flush(settings);
    http.expectOne(TOKENS_URL).flush(tokens);
    await settle(fixture);
  };

  const field = <T extends HTMLElement>(id: string): T => host.querySelector(`#${id}`) as T;
  const rows = (): HTMLElement[] => Array.from(host.querySelectorAll<HTMLElement>('.token-row'));
  const click = async (element: HTMLElement): Promise<void> => {
    element.click();
    await settle(fixture);
  };
  const typeLabel = async (value: string): Promise<void> => {
    typeInto(field<HTMLInputElement>('kc-mcp-label'), value);
    await settle(fixture);
  };
  describe('a token the server wants proof for', () => {
    const refuse = async (): Promise<void> => {
      await create();
      await typeLabel('laptop');
      await click(field('kc-mcp-create-button'));
      http.expectOne(TOKENS_URL).flush(null, { status: 403, statusText: 'no', headers: { 'X-Kc-Fresh-Sign-In': 'required' } });
      await settle(fixture);
    };

    it('shows the step, keeps the name and sends the same call once after the proof', async () => {
      await refuse();
      expect(field<HTMLInputElement>('kc-mcp-label').value).toBe('laptop');
      await typeLabel('typed since');
      http.expectOne('/api/session/second-factor').flush({ totpEnabled: false });
      await settle(fixture);
      typeInto(field<HTMLInputElement>('kc-step-up-password'), 'secret');
      await click(field('kc-step-up-submit'));
      http.expectOne('/api/session/step-up').flush(null);
      await settle(fixture);

      const repeated = http.expectOne(TOKENS_URL);
      expect((repeated.request.body as { label: string }).label).toBe('laptop');
      repeated.flush(null, { status: 403, statusText: 'no', headers: { 'X-Kc-Fresh-Sign-In': 'required' } });
      await settle(fixture);
      http.expectOne('/api/session/second-factor').flush({ totpEnabled: false });
    });

    it('drops the call on Cancel', async () => {
      await refuse();
      http.expectOne('/api/session/second-factor').flush({ totpEnabled: false });
      await settle(fixture);
      await click(field('kc-step-up-cancel'));

      expect(field('kc-step-up')).toBeNull();
      expect(field<HTMLInputElement>('kc-mcp-label').value).toBe('laptop');
    });
  });

  const mockModal = (result: Promise<unknown>) => {
    const configure = vi.fn();
    const open = vi
      .spyOn(TestBed.inject(NgbModal), 'open')
      .mockReturnValue({ componentInstance: { configure }, result, dismiss: vi.fn() } as unknown as NgbModalRef);
    return { open, configure };
  };

  afterEach(() => {
    http.verify();
    TestBed.resetTestingModule();
  });

  describe('create', () => {
    it('sends the label and the default scope, then shows the token once with a warning and a read-only field', async () => {
      await create();
      await typeLabel('  Phone ');

      await click(field('kc-mcp-create-button'));
      const post = http.expectOne((request) => request.method === 'POST');
      expect(post.request.url).toBe(TOKENS_URL);
      expect(post.request.body).toEqual({ label: 'Phone', scope: 'read' });
      post.flush(CREATED, { status: 201, statusText: 'Created' });
      await settle(fixture);
      http.expectOne((request) => request.method === 'GET' && request.url === TOKENS_URL).flush([ACTIVE]);
      await settle(fixture);

      const input = field<HTMLInputElement>('kc-mcp-created-token');
      expect(input.value).toBe(SECRET);
      expect(input.readOnly).toBe(true);
      expect(textOf(field('kc-mcp-created-warning'))).toContain('only once');
      expect(textOf(field('kc-mcp-clipboard-warning'))).toContain('clipboard history');
      expect(field<HTMLInputElement>('kc-mcp-label').value).toBe('');
      expect(notifier.success).toHaveBeenCalledWith('mcp-settings.created-done');
    });

    it('sends the chosen scope', async () => {
      await create();
      await typeLabel('Phone');
      const select = field<HTMLSelectElement>('kc-mcp-scope');
      select.value = 'write';
      select.dispatchEvent(new Event('change', { bubbles: true }));
      await settle(fixture);

      await click(field('kc-mcp-create-button'));

      expect(http.expectOne((request) => request.method === 'POST').request.body).toEqual({ label: 'Phone', scope: 'write' });
    });

    it('asks for the confirmation of a confirm scope, refuses the create without it and sends confirmed true with it', async () => {
      await create(CONFIRM_WRITE);
      await typeLabel('Phone');
      expect(field('kc-mcp-confirm-scope')).toBeNull();
      const select = field<HTMLSelectElement>('kc-mcp-scope');
      select.value = 'write';
      select.dispatchEvent(new Event('change', { bubbles: true }));
      await settle(fixture);

      expect(textOf(field('kc-mcp-confirm-scope-warning'))).toContain('write');
      await click(field('kc-mcp-create-button'));
      http.expectNone((request) => request.method === 'POST');
      expect(textOf(field('kc-mcp-error'))).toBe('First confirm that you want an access key with this scope.');

      await click(field('kc-mcp-confirm-scope-check'));
      await click(field('kc-mcp-create-button'));

      expect(http.expectOne((request) => request.method === 'POST').request.body).toEqual({ label: 'Phone', scope: 'write', confirmed: true });
    });

    it('forgets the confirmation when another scope is chosen and sends no confirmed field for a plain scope', async () => {
      await create(CONFIRM_WRITE);
      await typeLabel('Phone');
      const select = field<HTMLSelectElement>('kc-mcp-scope');
      select.value = 'write';
      select.dispatchEvent(new Event('change', { bubbles: true }));
      await settle(fixture);
      await click(field('kc-mcp-confirm-scope-check'));
      select.value = 'read';
      select.dispatchEvent(new Event('change', { bubbles: true }));
      await settle(fixture);
      select.value = 'write';
      select.dispatchEvent(new Event('change', { bubbles: true }));
      await settle(fixture);

      expect(field<HTMLInputElement>('kc-mcp-confirm-scope-check').checked).toBe(false);
      select.value = 'read';
      select.dispatchEvent(new Event('change', { bubbles: true }));
      await settle(fixture);
      await click(field('kc-mcp-create-button'));
      expect(http.expectOne((request) => request.method === 'POST').request.body).toEqual({ label: 'Phone', scope: 'read' });
    });

    it('copies the token to the clipboard and shows the copied state', async () => {
      await create();
      await typeLabel('Phone');
      await click(field('kc-mcp-create-button'));
      http.expectOne((request) => request.method === 'POST').flush(CREATED, { status: 201, statusText: 'Created' });
      await settle(fixture);
      http.expectOne((request) => request.method === 'GET' && request.url === TOKENS_URL).flush([ACTIVE]);
      await settle(fixture);

      field('kc-mcp-copy-token').click();
      await Promise.resolve();
      await Promise.resolve();
      fixture.detectChanges();

      expect(writeText).toHaveBeenCalledWith(SECRET);
      expect(field('kc-mcp-copy-token').getAttribute('aria-label')).toBe('Copied');
      await settle(fixture);
      expect(field('kc-mcp-copy-token').getAttribute('aria-label')).toBe('Copy');
    });

    it('removes the token from the page when it is dismissed', async () => {
      await create();
      await typeLabel('Phone');
      await click(field('kc-mcp-create-button'));
      http.expectOne((request) => request.method === 'POST').flush(CREATED, { status: 201, statusText: 'Created' });
      await settle(fixture);
      http.expectOne((request) => request.method === 'GET' && request.url === TOKENS_URL).flush([ACTIVE]);
      await settle(fixture);

      await click(field('kc-mcp-dismiss'));

      expect(field('kc-mcp-created')).toBeNull();
      expect(host.innerHTML).not.toContain(SECRET);
      expect(host.querySelector('input[value="' + SECRET + '"]')).toBeNull();
    });

    it('asks for a name and sends nothing when the label is empty', async () => {
      await create();

      await click(field('kc-mcp-create-button'));

      expect(textOf(field('kc-mcp-label-error'))).toBe('Enter a name for the access key.');
    });

    it('shows the too-many text for a 409', async () => {
      await create();
      await typeLabel('Phone');

      await click(field('kc-mcp-create-button'));
      http.expectOne((request) => request.method === 'POST').flush(null, { status: 409, statusText: 'Conflict' });
      await settle(fixture);

      expect(textOf(field('kc-mcp-error'))).toBe('You have reached the maximum number of active access keys. Revoke one first.');
      expect(field('kc-mcp-created')).toBeNull();
    });

    it('explains the recovery restriction instead of the generic text', async () => {
      await create();
      await typeLabel('Phone');

      await click(field('kc-mcp-create-button'));
      http
        .expectOne((request) => request.method === 'POST')
        .flush(null, { status: 403, statusText: 'Forbidden', headers: { 'X-Kc-Restricted': 'recovery' } });
      await settle(fixture);

      expect(textOf(field('kc-mcp-error'))).toBe(
        'This session is restricted because you signed in with a recovery code. Sign in with your password and a code from your authenticator app instead. If the app is lost, ask the person who runs the server to reset the sign-in; you then set it up again.',
      );
    });

    it('leaves the recovery restriction to the app when it handles it itself', async () => {
      await create(SETTINGS, [ACTIVE, REVOKED], BASE_URL, undefined, (error) => isRecoveryRestricted(error));
      await typeLabel('Phone');

      await click(field('kc-mcp-create-button'));
      http
        .expectOne((request) => request.method === 'POST')
        .flush(null, { status: 403, statusText: 'Forbidden', headers: { 'X-Kc-Restricted': 'recovery' } });
      await settle(fixture);

      expect(textOf(field('kc-mcp-error'))).toBe('');
    });

    it('shows the label text for a 400 that names Label', async () => {
      await create();
      await typeLabel('Phone');

      await click(field('kc-mcp-create-button'));
      http.expectOne((request) => request.method === 'POST').flush({ errors: { Label: ['x'] } }, { status: 400, statusText: 'Bad Request' });
      await settle(fixture);

      expect(textOf(field('kc-mcp-label-error'))).toContain('at most 60 characters');
    });

    it('hides the scope select and sends no scope when the API offers none', async () => {
      await create(NO_SCOPES, []);
      await typeLabel('Phone');

      expect(field('kc-mcp-scope')).toBeNull();
      await click(field('kc-mcp-create-button'));

      expect(http.expectOne((request) => request.method === 'POST').request.body).toEqual({ label: 'Phone' });
    });

    it('limits the label to 60 characters', async () => {
      await create();

      expect(field<HTMLInputElement>('kc-mcp-label').maxLength).toBe(60);
    });
  });

  describe('list', () => {
    it('shows label, start and end of the token, scope, dates, last use and state, but never a secret', async () => {
      await create();

      expect(rows().length).toBe(2);
      expect(textOf(rows()[0].querySelector('.token-label'))).toBe('Laptop');
      expect(textOf(rows()[0].querySelector('.token-key'))).toBe('kcm_ab…wxyz');
      expect(textOf(rows()[0].querySelector('.token-state'))).toBe('Active');
      expect(textOf(rows()[0].querySelector('.token-scope'))).toBe('Scope: Read only');
      expect(textOf(rows()[0].querySelector('.token-last-used'))).toContain('never used');
      expect(textOf(rows()[1].querySelector('.token-state'))).toBe('Revoked');
      expect(textOf(rows()[1].querySelector('.token-last-used'))).not.toContain('never used');
    });

    it('offers a revoke button only for an active token', async () => {
      await create();

      expect(rows()[0].querySelector('.token-revoke')).not.toBeNull();
      expect(rows()[1].querySelector('.token-revoke')).toBeNull();
    });

    it('shows the app word of a scope and the scope itself where the app has none', async () => {
      await create(SETTINGS, [ACTIVE, { ...ACTIVE, id: 'w', scope: 'write' }]);

      expect(textOf(rows()[0].querySelector('.token-scope'))).toBe('Scope: Read only');
      expect(textOf(rows()[1].querySelector('.token-scope'))).toBe('Scope: write');
      const options = Array.from(field<HTMLSelectElement>('kc-mcp-scope').options).map((option) => [option.value, textOf(option)]);
      expect(options).toEqual([
        ['read', 'Read only'],
        ['write', 'write'],
      ]);
    });

    it('marks a token of a confirm scope with a warning icon and shows the calls of the window when the app counts them', async () => {
      await create(CONFIRM_WRITE, [ACTIVE, { ...ACTIVE, id: 'w', scope: 'write', callCount: 7 }]);

      expect(rows()[0].querySelector('.token-scope-warning')).toBeNull();
      expect(rows()[1].querySelector('.token-scope-warning')).not.toBeNull();
      expect(textOf(rows()[0].querySelector('.token-calls'))).toContain('30');
      expect(textOf(rows()[1].querySelector('.token-calls'))).toContain('7');
    });

    it('shows no calls line and no warning icon when the app has neither', async () => {
      await create();

      expect(host.querySelector('.token-calls')).toBeNull();
      expect(host.querySelector('.token-scope-warning')).toBeNull();
    });

    it('shows no scope column without scopes', async () => {
      await create(NO_SCOPES);

      expect(rows()[0].querySelector('.token-scope')).toBeNull();
    });

    it('says that there are no tokens', async () => {
      await create(SETTINGS, []);

      expect(textOf(field('kc-mcp-empty'))).toBe('You have no access keys yet.');
    });

    it('shows the limit and the lifetime', async () => {
      await create();

      expect(textOf(field('kc-mcp-limits'))).toContain('at most 5 active access keys');
      expect(textOf(field('kc-mcp-limits'))).toContain('90 days');
    });
  });

  describe('revoke', () => {
    it('asks first and sends nothing before the answer', async () => {
      await create();
      const { open, configure } = mockModal(new Promise(() => undefined));

      await click(rows()[0].querySelector('.token-revoke') as HTMLElement);

      expect(open.mock.calls[0][0]).toBe(KcConfirmDialogComponent);
      expect(configure).toHaveBeenCalledWith({
        titleKey: 'mcp-settings.revoke-title',
        messageKey: 'mcp-settings.revoke-message',
        messageParams: { label: 'Laptop' },
        confirmKey: 'mcp-settings.revoke',
      });
      http.expectNone({ method: 'DELETE', url: `${TOKENS_URL}/${ID}` });
    });

    it('moves the focus to the card heading once the revoke is confirmed, never onto a destructive button', async () => {
      await create();
      mockModal(Promise.resolve(true));
      const revoke = rows()[0].querySelector('.token-revoke') as HTMLElement;

      revoke.focus();
      await click(revoke);
      await Promise.resolve();
      http.expectOne({ method: 'DELETE', url: `${TOKENS_URL}/${ID}` }).flush(null, { status: 204, statusText: 'No Content' });
      await settle(fixture);
      http.expectOne((request) => request.method === 'GET' && request.url === TOKENS_URL).flush([REVOKED]);
      await settle(fixture);

      expect(document.activeElement).toBe(host.querySelector('#kc-mcp-title'));
    });

    it('sends a DELETE after the confirmation and loads the list again', async () => {
      await create();
      mockModal(Promise.resolve(true));

      await click(rows()[0].querySelector('.token-revoke') as HTMLElement);
      await Promise.resolve();
      http.expectOne({ method: 'DELETE', url: `${TOKENS_URL}/${ID}` }).flush(null, { status: 204, statusText: 'No Content' });
      await settle(fixture);
      http.expectOne((request) => request.method === 'GET' && request.url === TOKENS_URL).flush([REVOKED]);
      await settle(fixture);

      expect(rows().length).toBe(1);
      expect(notifier.success).toHaveBeenCalledWith('mcp-settings.revoked');
    });

    it('sends nothing when the question is cancelled', async () => {
      await create();
      mockModal(Promise.reject(new Error('dismissed')));

      await click(rows()[0].querySelector('.token-revoke') as HTMLElement);
      await Promise.resolve();
      await settle(fixture);

      http.expectNone({ method: 'DELETE', url: `${TOKENS_URL}/${ID}` });
      expect((rows()[0].querySelector('.token-revoke') as HTMLButtonElement).disabled).toBe(false);
    });
  });

  describe('connection examples', () => {
    it('contain the public address with the route, the server name and the placeholder, never a real token', async () => {
      await create();
      await typeLabel('Phone');
      await click(field('kc-mcp-create-button'));
      http.expectOne((request) => request.method === 'POST').flush(CREATED, { status: 201, statusText: 'Created' });
      await settle(fixture);
      http.expectOne((request) => request.method === 'GET' && request.url === TOKENS_URL).flush([ACTIVE]);
      await settle(fixture);

      const json = textOf(host.querySelector('#kc-mcp-snippet-json code'));
      const cli = textOf(host.querySelector('#kc-mcp-snippet-cli code'));
      for (const snippet of [json, cli]) {
        expect(snippet).toContain(`${BASE_URL}/mcp`);
        expect(snippet).toContain('demo-server');
        expect(snippet).toContain('Bearer <TOKEN>');
        expect(snippet).not.toContain(SECRET);
      }
    });

    it('copy the snippet without a token', async () => {
      await create();

      await click(field('kc-mcp-copy-cli'));
      await click(field('kc-mcp-copy-json'));

      expect(writeText.mock.calls[0][0]).toBe(
        `claude mcp add --transport http demo-server ${BASE_URL}/mcp --header "Authorization: Bearer <TOKEN>"`,
      );
      expect(writeText.mock.calls[1][0]).toContain('"url": "https://app.example.org/mcp"');
    });

    it('warn when the public address is plain http to another machine', async () => {
      await create(SETTINGS, [ACTIVE], 'http://app.example.org');

      const warning = field('kc-mcp-insecure-address');
      expect(warning).not.toBeNull();
      expect(warning.getAttribute('role')).toBe('alert');
      expect(textOf(warning)).toContain('http://app.example.org');
      expect(textOf(warning)).toContain('https');
    });

    it('are left out when the app brings its own guide, the warning about plain http stays', async () => {
      await create(SETTINGS, [ACTIVE], 'http://app.example.org', false);

      expect(field('kc-mcp-snippets-title')).toBeNull();
      expect(field('kc-mcp-snippet-json')).toBeNull();
      expect(field('kc-mcp-snippet-cli')).toBeNull();
      expect(field('kc-mcp-insecure-address')).not.toBeNull();
    });

    it.each([BASE_URL, 'http://localhost:4300', 'http://127.0.0.1:5180'])('do not warn for %s', async (baseUrl) => {
      await create(SETTINGS, [ACTIVE], baseUrl);

      expect(field('kc-mcp-insecure-address')).toBeNull();
    });
  });

  describe('loading', () => {
    it('shows a load error with a command to load again', async () => {
      notifier = { error: vi.fn(), success: vi.fn() };
      TestBed.configureTestingModule({
        imports: [KcMcpTokenCardComponent],
        providers: [provideHttpClient(), provideHttpClientTesting(), kcTestConfig({ notifier }), kcTestTranslation()],
      });
      useEnglish();
      http = TestBed.inject(HttpTestingController);
      fixture = TestBed.createComponent(KcMcpTokenCardComponent);
      host = fixture.nativeElement as HTMLElement;
      await settle(fixture);
      http.expectOne(SETTINGS_URL).flush(null, { status: 500, statusText: 'x' });
      http.expectOne(TOKENS_URL).flush(null, { status: 500, statusText: 'x' });
      await settle(fixture);

      expect(textOf(field('kc-mcp-load-error'))).toBe('That did not work. Please try again.');
      expect(field('kc-mcp-create')).toBeNull();

      await click(field('kc-mcp-reload'));
      http.expectOne(SETTINGS_URL).flush(SETTINGS);
      http.expectOne(TOKENS_URL).flush([]);
      await settle(fixture);
      expect(field('kc-mcp-create')).not.toBeNull();
    });

    it('falls back to the address of the page without KC_MCP_PUBLIC_BASE_URL', () => {
      TestBed.configureTestingModule({});

      expect(TestBed.inject(KC_MCP_PUBLIC_BASE_URL)).toBe(window.location.origin);
    });
  });

  describe('focus of an opened part', () => {
    it('goes to the new token and back to the name field once it is dismissed', async () => {
      await create();
      await typeLabel('Phone');
      await click(field('kc-mcp-create-button'));
      http.expectOne((request) => request.method === 'POST').flush(CREATED, { status: 201, statusText: 'Created' });
      await settle(fixture);
      http.expectOne((request) => request.method === 'GET' && request.url === TOKENS_URL).flush([ACTIVE]);
      await settle(fixture);
      expect(document.activeElement).toBe(field('kc-mcp-created-token'));

      await click(field('kc-mcp-dismiss'));

      expect(document.activeElement).toBe(field('kc-mcp-label'));
    });
  });


  describe('unsaved input', () => {
    const unsaved = (): boolean => TestBed.inject(KcUnsavedInputService).hasUnsavedInput();
    const once = (): boolean => TestBed.inject(KcUnsavedInputService).hasOnceValue();

    it('reports the typed name, then the new token until it is hidden', async () => {
      await create();
      expect(unsaved()).toBe(false);
      await typeLabel('My tool');
      expect(unsaved()).toBe(true);
      expect(once()).toBe(false);

      await click(field('kc-mcp-create-button'));
      http.expectOne({ method: 'POST', url: TOKENS_URL }).flush({ ...ACTIVE, id: 'new', label: 'My tool', token: 'kc_secret_token' });
      await settle(fixture);
      http.expectOne(TOKENS_URL).flush([ACTIVE]);
      await settle(fixture);
      expect(once()).toBe(true);

      await typeLabel('Second tool');
      expect(field<HTMLButtonElement>('kc-mcp-create-button').disabled).toBe(true);
      field('kc-mcp-label').dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', bubbles: true }));
      await settle(fixture);
      http.expectNone({ method: 'POST', url: TOKENS_URL });
      await typeLabel('');

      await click(field('kc-mcp-dismiss'));
      expect(unsaved()).toBe(false);
    });
  });

  describe('what it tells the page that folds it', () => {
    const lastAccess = async (tokens: readonly McpToken[], settings: McpSettings = CONFIRM_WRITE): Promise<unknown> => {
      const told: unknown[] = [];
      TestBed.configureTestingModule({
        imports: [KcMcpTokenCardComponent],
        providers: [provideHttpClient(), provideHttpClientTesting(), kcTestConfig(), kcTestTranslation(), { provide: KC_MCP_PUBLIC_BASE_URL, useValue: BASE_URL }],
      });
      http = TestBed.inject(HttpTestingController);
      fixture = TestBed.createComponent(KcMcpTokenCardComponent);
      fixture.componentInstance.access.subscribe((value) => told.push(value));
      await settle(fixture);
      http.expectOne(SETTINGS_URL).flush(settings);
      http.expectOne(TOKENS_URL).flush(tokens);
      await settle(fixture);
      return told.at(-1);
    };

    it('counts a scope other than the default one as wide, also where no scope needs a confirmation', async () => {
      expect(await lastAccess([ACTIVE, { ...ACTIVE, id: 'wide', scope: 'write' }], SETTINGS)).toMatchObject({ activeTokens: 2, wideTokens: 1 });
    });

    it('counts the active tokens and those of another scope than the default one', async () => {
      expect(await lastAccess([ACTIVE, REVOKED, { ...ACTIVE, id: 'wide', scope: 'write' }])).toEqual({
        activeTokens: 2,
        wideTokens: 1,
        failed: false,
        insecureAddress: false,
      });
    });

    it('says that there is none', async () => {
      expect(await lastAccess([REVOKED])).toEqual({ activeTokens: 0, wideTokens: 0, failed: false, insecureAddress: false });
    });
  });
});
