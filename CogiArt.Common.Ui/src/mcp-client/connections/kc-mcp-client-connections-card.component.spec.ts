// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpHeaders, provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { NgbModal, NgbModalRef } from '@ng-bootstrap/ng-bootstrap';
import { TranslateService } from '@ngx-translate/core';
import type { Mock } from 'vitest';
import { RECOVERY_RESTRICTED, RECOVERY_RESTRICTED_HEADER } from '../../core';
import { pressEnter } from '../../core/refuse-held-key/press-keys.testing';
import { settle, textOf, typeInto } from '../../testing/dom.testing';
import { APP_HANDLED_BODY, APP_HANDLED_STATUS, handledByTestApp } from '../../testing/handled-by-app.testing';
import { kcTestConfig } from '../../testing/kc-test-config.testing';
import { kcTestTranslation, useEnglish } from '../../testing/kc-translation.testing';
import { KC_MCP_TOOL_NAME_KEYS } from '../shared/kc-mcp-tool-name-keys.token';
import { McpClientConnection } from '../shared/mcp-client-connection.interface';
import { McpClientSettings } from '../shared/mcp-client-settings.interface';
import { McpClientTool } from '../shared/mcp-client-tool.interface';
import { KcMcpClientConnectionsCardComponent } from './kc-mcp-client-connections-card.component';
import { KcSessionEndService, KcUnsavedInputService } from '../../core';

const SETTINGS_URL = '/api/mcp-client/settings';
const CONNECTIONS_URL = '/api/mcp-client/connections';
const ID = '6f1c2b8e-1d2a-4c55-9a7e-0b1f2e3d4c5a';
const CONNECTION_URL = `${CONNECTIONS_URL}/${ID}`;
const TOOLS_URL = `${CONNECTION_URL}/tools`;
const SECRET = 'top-secret-value-9876';
const SETTINGS: McpClientSettings = {
  allowedHttpsHosts: ['tools.example.org'],
  callDeadlineSeconds: 30,
  maxResponseBytes: 1_048_576,
  maxToolCallsPerRun: 8,
  maxConcurrentCalls: 2,
  maxConnections: 10,
  plainHttpAllowed: true,
};
const CONNECTION: McpClientConnection = {
  id: ID,
  key: 'mail',
  name: 'Mail reader',
  baseUrl: 'http://127.0.0.1:5100',
  displaySuffix: 'wxyz',
  tokenSetUtc: '2026-12-01T10:00:00Z',
  enabled: true,
  serverName: 'mail-server',
  serverVersion: '1.2.0',
  acceptedServerName: 'mail-server',
  acceptedServerVersion: '1.1.0',
  serverChanged: false,
  protocolVersion: '2025-06-18',
  scopesSeen: null,
  lastCheckedUtc: '2026-12-02T10:00:00Z',
  lastStatus: 'Ok',
  reachesOutside: true,
  toolCounts: { accepted: 2, new: 1, changed: 1, gone: 0, unusable: 0 },
  tokenExpiresUtc: null,
  tokenRenewedUtc: null,
  tokenRenewalFailedUtc: null,
  madeBySetup: false,
};
const TOOL: McpClientTool = {
  id: 't-new',
  name: 'search_mail',
  title: 'Search mail',
  description: 'Finds mails by words.',
  inputSchema: { type: 'object', properties: { query: { type: 'string' } } },
  hints: { readOnly: true, destructive: false, idempotent: true, openWorld: null },
  state: 'New',
  policy: 'Off',
  effectivePolicy: 'Off',
  suggestedPolicy: 'Allowed',
  mayBeAllowed: true,
  seenFingerprint: 'fp-new',
  accepted: null,
  unusableReason: null,
  firstSeenUtc: '2026-12-02T10:00:00Z',
  lastSeenUtc: '2026-12-02T10:00:00Z',
  acceptedUtc: null,
  goneUtc: null,
};
const WRITE_TOOL: McpClientTool = {
  ...TOOL,
  id: 't-write',
  name: 'create_draft',
  title: null,
  description: 'Writes a draft now.',
  hints: { readOnly: false, destructive: true, idempotent: null, openWorld: null },
  state: 'Changed',
  policy: 'Confirm',
  effectivePolicy: 'Off',
  suggestedPolicy: 'Confirm',
  mayBeAllowed: false,
  seenFingerprint: 'fp-write',
  accepted: { title: null, description: 'Writes a draft.', inputSchema: {} },
};
const GONE_TOOL: McpClientTool = { ...TOOL, id: 't-gone', name: 'old_tool', state: 'Gone', suggestedPolicy: 'Off', seenFingerprint: 'fp-gone' };

describe('KcMcpClientConnectionsCardComponent', () => {
  let fixture: ComponentFixture<KcMcpClientConnectionsCardComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;
  let notifier: { error: Mock<(textKey: string) => void>; success: Mock<(textKey: string) => void> };

  const configure = (errorHandledByApp?: (error: unknown) => boolean): void => {
    notifier = { error: vi.fn<(textKey: string) => void>(), success: vi.fn<(textKey: string) => void>() };
    TestBed.configureTestingModule({
      imports: [KcMcpClientConnectionsCardComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        kcTestConfig(errorHandledByApp ? { notifier, errorHandledByApp } : { notifier }),
        kcTestTranslation(),
        { provide: KC_MCP_TOOL_NAME_KEYS, useValue: { search_mail: 'test.tool.search-mail', list_drafts: 'test.tool.list-drafts' } },
      ],
    });
    useEnglish();
    TestBed.inject(TranslateService).setTranslation('en', { 'test.tool.search-mail': 'Search the mail', 'test.tool.list-drafts': 'List drafts' }, true);
    http = TestBed.inject(HttpTestingController);
  };

  const start = async (): Promise<void> => {
    fixture = TestBed.createComponent(KcMcpClientConnectionsCardComponent);
    host = fixture.nativeElement as HTMLElement;
    await settle(fixture);
  };

  const create = async (
    connections: readonly McpClientConnection[] = [CONNECTION],
    errorHandledByApp?: (error: unknown) => boolean,
  ): Promise<void> => {
    configure(errorHandledByApp);
    await start();
    http.expectOne(SETTINGS_URL).flush(SETTINGS);
    http.expectOne(CONNECTIONS_URL).flush(connections);
    await settle(fixture);
  };

  const field = <T extends HTMLElement>(id: string): T => host.querySelector(`#${id}`) as T;
  const row = (): HTMLElement => host.querySelector('.connection-row') as HTMLElement;
  const inRow = <T extends HTMLElement>(selector: string): T => row().querySelector(selector) as T;
  const click = async (element: HTMLElement): Promise<void> => {
    element.click();
    await settle(fixture);
  };
  const trigger = (): HTMLButtonElement => inRow<HTMLButtonElement>('.actions-menu-trigger');
  const menu = (): HTMLElement | null => row().querySelector('[role="menu"]');
  const press = async (element: HTMLElement, key: string): Promise<void> => {
    element.dispatchEvent(new KeyboardEvent('keydown', { key, bubbles: true, cancelable: true }));
    await settle(fixture);
  };
  const menuItem = async <T extends HTMLElement = HTMLButtonElement>(selector: string): Promise<T> => {
    if (menu() === null) await click(trigger());
    return inRow<T>(selector);
  };
  const choose = async (selector: string): Promise<void> => click(await menuItem(selector));
  const mockModal = (result: Promise<unknown>) =>
    vi
      .spyOn(TestBed.inject(NgbModal), 'open')
      .mockReturnValue({ componentInstance: { configure: vi.fn() }, result, dismiss: vi.fn() } as unknown as NgbModalRef);

  afterEach(() => {
    http.verify();
    TestBed.resetTestingModule();
  });

  it('keeps the data-flow notice reachable in the intro, also when both reads fail', async () => {
    configure();
    await start();
    http.expectOne(SETTINGS_URL).flush('boom', { status: 500, statusText: 'Server Error' });
    http.expectOne(CONNECTIONS_URL).flush('boom', { status: 500, statusText: 'Server Error' });
    await settle(fixture);

    const short = field('kc-mcp-client-data-flow-short');
    expect(short.getAttribute('role')).toBe('note');
    expect(short.closest('.explanation-more, details, [hidden]')).toBeNull();
    expect(textOf(short)).toBe('What a connected app delivers goes to the language model of TestApp.');
    const note = field('kc-mcp-client-data-flow');
    expect(note.getAttribute('role')).toBe('note');
    expect(note.closest('.explanation-more')?.hasAttribute('hidden')).toBe(true);
    await click(field('kc-mcp-client-intro-toggle'));
    expect(note.closest('.explanation-more')?.hasAttribute('hidden')).toBe(false);
    expect(textOf(note)).toContain('through your AI provider');
    expect(field('kc-mcp-client-load-error')).not.toBeNull();
  });

  it('on a server offers https only and says that a stored http address has to change', async () => {
    configure();
    await start();
    http.expectOne(SETTINGS_URL).flush({ ...SETTINGS, plainHttpAllowed: false });
    http.expectOne(CONNECTIONS_URL).flush([CONNECTION]);
    await settle(fixture);

    expect(textOf(field('kc-mcp-client-settings'))).toContain('There is no http on a server');
    expect(textOf(inRow('.connection-https-needed'))).toContain('change it to https');
  });

  it('shows the settings and each connection with the token only as its last characters', async () => {
    await create();

    const settings = textOf(field('kc-mcp-client-settings'));
    expect(settings).toContain('tools.example.org');
    expect(settings).toContain('30');
    expect(settings).toContain('8');
    expect(settings).toContain('10');
    const text = textOf(row());
    expect(text).toContain('Mail reader');
    expect(text).toContain('mail');
    expect(text).toContain('http://127.0.0.1:5100');
    expect(textOf(inRow('.connection-secret'))).toBe('…wxyz');
    expect(textOf(inRow('.connection-status'))).toBe('Reachable');
    expect(inRow('.connection-checked')).not.toBeNull();
    expect(textOf(inRow('.connection-counts'))).toContain('2');
    expect(inRow('.connection-review')).not.toBeNull();
    const details = inRow<HTMLDetailsElement>('details.connection-details');
    expect(details.open).toBe(false);
    expect(textOf(details.querySelector('summary'))).toBe('Details');
    for (const folded of ['.connection-key', '.connection-address', '.connection-secret', '.connection-token-end', '.connection-checked', '.connection-server', '.connection-accepted-server']) {
      expect(details.querySelector(folded), folded).not.toBeNull();
    }
    for (const shown of ['.connection-name', '.connection-status', '.connection-counts', '.connection-outside']) {
      expect(details.querySelector(shown), shown).toBeNull();
    }
    expect(inRow('.connection-server-changed')).toBeNull();
  });

  it('says that the end of the token is not known instead of leaving it out', async () => {
    await create();

    expect(inRow('.connection-token-end').textContent).toContain('not known');
    expect(inRow('.connection-token-renewed')).toBeNull();
    expect(inRow('.connection-token-notice')).toBeNull();
  });

  it('shows the end and the last renewal of a connection a setup made', async () => {
    await create([{ ...CONNECTION, madeBySetup: true, tokenExpiresUtc: '2999-05-06T10:00:00Z', tokenRenewedUtc: '2026-12-03T10:00:00Z' }]);

    expect(inRow('.connection-token-end').textContent).toContain('2999');
    expect(inRow('.connection-token-renewed').textContent).toContain('2026');
    expect(inRow('.connection-token-notice')).toBeNull();
  });

  it('says what to do when the token has expired', async () => {
    await create([{ ...CONNECTION, tokenExpiresUtc: '2020-05-06T10:00:00Z' }]);

    const notice = inRow('.connection-token-notice');
    expect(notice.classList).toContain('alert-danger');
    expect(notice.textContent).toContain('2020');
    expect(notice.textContent).toContain('"Mail reader" no longer lets this app in');
    expect(notice.textContent).toContain('Replace access key');
  });

  it('warns when the token is no longer renewed', async () => {
    await create([{ ...CONNECTION, madeBySetup: true, tokenExpiresUtc: '2999-05-06T10:00:00Z', tokenRenewalFailedUtc: '2026-12-04T10:00:00Z' }]);

    const notice = inRow('.connection-token-notice');
    expect(notice.classList).toContain('alert-warning');
    expect(notice.textContent).toContain('could not be renewed since');
  });

  it('warns when another server answers and shows the seen and the accepted name and version', async () => {
    await create([{ ...CONNECTION, serverName: 'squatter', serverVersion: '9.9', serverChanged: true, toolCounts: { ...CONNECTION.toolCounts, new: 0, changed: 0 } }]);

    const warning = inRow('.connection-server-changed');
    expect(warning.getAttribute('role')).toBe('alert');
    expect(textOf(warning)).toContain('squatter 9.9');
    expect(textOf(warning)).toContain('mail-server 1.1.0');
    expect(textOf(warning)).toContain('off');
    expect(textOf(inRow('.connection-server'))).toContain('squatter 9.9');
    expect(textOf(inRow('.connection-accepted-server'))).toContain('mail-server 1.1.0');
    expect(inRow('.connection-review')).toBeNull();
  });

  it('tells about a new version of the accepted server as information only', async () => {
    await create([{ ...CONNECTION, serverVersion: '1.2.0', acceptedServerVersion: '1.1.0', serverChanged: false }]);

    const updated = inRow('.connection-server-updated');
    expect(textOf(updated)).toContain('1.1.0');
    expect(textOf(updated)).toContain('1.2.0');
    expect(updated.getAttribute('role')).toBeNull();
    expect(inRow('.connection-server-changed')).toBeNull();
  });

  it('does not tell about a version when the server changed or the versions match', async () => {
    await create([{ ...CONNECTION, serverName: 'squatter', serverVersion: '9.9', serverChanged: true }]);
    expect(inRow('.connection-server-updated')).toBeNull();
  });

  it.each([
    [['work', 'all'], 'Permissions of this access key: work, all'],
    [[], 'Permissions of this access key: none reported by the app'],
    [null, 'Permissions of this access key: not reported'],
  ])('shows the token scopes the server reported (%j) as information', async (scopesSeen, text) => {
    await create([{ ...CONNECTION, scopesSeen }]);
    expect(textOf(inRow('.connection-scopes'))).toBe(text);
  });

  it.each([
    ['unmasked', 'May read messages unchanged'],
    ['masked', 'Reads messages with placeholders'],
    ['own-orders', 'Sees only the orders created through this access'],
    ['all-orders', 'Sees all orders'],
  ])('says in words what the right %s allows, unfolded, and keeps the raw value in the details', async (scope, words) => {
    await create([{ ...CONNECTION, scopesSeen: [scope] }]);

    const rights = inRow('.connection-rights');
    expect(rights.closest('details')).toBeNull();
    expect(textOf(rights)).toContain(words);
    expect(textOf(rights)).not.toContain(scope);
    expect(textOf(inRow('details.connection-details .connection-scopes'))).toContain(scope);
  });

  it('shows a right it does not know as the app sends it, next to the known ones', async () => {
    await create([{ ...CONNECTION, scopesSeen: ['unmasked', 'write-everything', 'constructor'] }]);

    const rights = textOf(inRow('.connection-rights'));
    expect(rights).toContain('May read messages unchanged');
    expect(rights).toContain('write-everything');
    expect(rights).toContain('constructor');
  });

  it.each([
    [{ accepted: 11, new: 0, changed: 0, gone: 0, unusable: 0 }, '11 tools approved'],
    [{ accepted: 1, new: 0, changed: 0, gone: 0, unusable: 0 }, '1 tool approved'],
    [{ accepted: 3, new: 2, changed: 1, gone: 1, unusable: 1 }, '3 tools approved, 2 new, 1 changed, 1 vanished, 1 unusable'],
  ])('counts the tools and leaves out only the zeros (%j)', async (toolCounts, text) => {
    await create([{ ...CONNECTION, toolCounts }]);
    expect(textOf(inRow('.connection-counts'))).toBe(text);
  });

  it('says when the switch asks and when it does not', async () => {
    await create();

    const hint = textOf(host.querySelector('#kc-mcp-client-outside-hint'));
    expect(hint).toContain('before every call');
    expect(hint).toContain('not directly from you');
    expect(hint).toContain('Ask me each time');
  });

  it('shows no token scopes before the first check', async () => {
    await create([{ ...CONNECTION, scopesSeen: null, lastCheckedUtc: null }]);
    expect(inRow('.connection-scopes')).toBeNull();
    expect(inRow('.connection-rights')).toBeNull();
  });

  describe('add panel', () => {
    const open = async (): Promise<HTMLInputElement> => {
      await click(field('kc-mcp-client-add'));
      return field<HTMLInputElement>('kc-mcp-client-add-token');
    };

    const fill = async (secretInput: HTMLInputElement): Promise<void> => {
      typeInto(field<HTMLInputElement>('kc-mcp-client-add-name'), 'Mail Reader 2');
      typeInto(field<HTMLInputElement>('kc-mcp-client-add-address'), 'http://127.0.0.1:5200');
      secretInput.value = SECRET;
      await settle(fixture);
    };

    it('keeps the entry while a proof is missing and adds the same connection after it', async () => {
      await create();
      await fill(await open());
      await click(field('kc-mcp-client-add-submit'));
      http.expectOne((request) => request.method === 'POST').flush(null, { status: 403, statusText: 'no', headers: { 'X-Kc-Fresh-Sign-In': 'required' } });
      await settle(fixture);
      expect(field<HTMLInputElement>('kc-mcp-client-add-name').value).toBe('Mail Reader 2');
      http.expectOne('/api/session/second-factor').flush({ totpEnabled: false });
      await settle(fixture);
      typeInto(field<HTMLInputElement>('kc-step-up-password'), 'secret');
      await click(field('kc-step-up-submit'));
      http.expectOne('/api/session/step-up').flush(null);
      await settle(fixture);

      const repeated = http.expectOne((request) => request.method === 'POST' && request.url === CONNECTIONS_URL);
      expect((repeated.request.body as { token: string }).token).toBe(SECRET);
      repeated.flush(null);
      http.expectOne(CONNECTIONS_URL).flush([CONNECTION]);
      await settle(fixture);
    });

    it('lets the typed token go when the person signs out; name and address stay and are still unsaved', async () => {
      await create();
      const secretInput = await open();
      await fill(secretInput);
      typeInto(secretInput, SECRET);
      TestBed.inject(KcSessionEndService).leave();
      await settle(fixture);

      expect(secretInput.value).toBe('');
      expect(field<HTMLInputElement>('kc-mcp-client-add-name').value).toBe('Mail Reader 2');
      expect(field<HTMLInputElement>('kc-mcp-client-add-address').value).toBe('http://127.0.0.1:5200');
      expect(TestBed.inject(KcUnsavedInputService).hasUnsavedInput()).toBe(true);
    });

    it('lets the token kept for the proof go when the person signs out', async () => {
      await create();
      await fill(await open());
      await click(field('kc-mcp-client-add-submit'));
      http.expectOne((request) => request.method === 'POST').flush(null, { status: 403, statusText: 'no', headers: { 'X-Kc-Fresh-Sign-In': 'required' } });
      await settle(fixture);
      http.expectOne('/api/session/second-factor').flush({ totpEnabled: false });
      await settle(fixture);
      expect(field('kc-step-up')).not.toBeNull();

      TestBed.inject(KcSessionEndService).leave();
      await settle(fixture);

      expect(field('kc-step-up')).toBeNull();
    });

    it('drops the kept token after five minutes without a proof and says that nothing happened', async () => {
      await create();
      await fill(await open());
      vi.useFakeTimers();
      (field('kc-mcp-client-add-submit') as HTMLElement).click();
      http.expectOne((request) => request.method === 'POST').flush(null, { status: 403, statusText: 'no', headers: { 'X-Kc-Fresh-Sign-In': 'required' } });
      fixture.detectChanges();
      http.expectOne('/api/session/second-factor').flush({ totpEnabled: false });

      vi.advanceTimersByTime(300_000);
      fixture.detectChanges();
      vi.useRealTimers();

      expect(field('kc-step-up')).toBeNull();
      expect(textOf(field('kc-step-up-lapsed'))).toContain('Nothing was changed');
    });

    it('suggests the key from the name, keeps the token in a password field and sends it once in the body', async () => {
      await create();
      const secretInput = await open();
      expect(secretInput.type).toBe('password');
      expect(secretInput.getAttribute('autocomplete')).toBe('new-password');
      await fill(secretInput);
      expect(field<HTMLInputElement>('kc-mcp-client-add-key').value).toBe('mailreader2');

      await click(field('kc-mcp-client-add-submit'));
      expect(secretInput.value).toBe('');
      const post = http.expectOne((request) => request.method === 'POST' && request.url === CONNECTIONS_URL);
      expect(post.request.body).toEqual({ key: 'mailreader2', name: 'Mail Reader 2', baseUrl: 'http://127.0.0.1:5200', token: SECRET, reachesOutside: true });
      post.flush({ ...CONNECTION, id: 'new' }, { status: 201, statusText: 'Created' });
      await settle(fixture);
      http.expectOne(CONNECTIONS_URL).flush([CONNECTION]);
      http.expectOne(`${CONNECTIONS_URL}/new/tools`).flush([]);
      await settle(fixture);

      expect(field('kc-mcp-client-add-panel')).toBeNull();
      expect(notifier.success).toHaveBeenCalledWith('mcp-client.added');
      expect(textOf(host)).not.toContain(SECRET);
    });

    it('shows the switch on in the dialog and sends what the owner set', async () => {
      await create();
      const secretInput = await open();
      await fill(secretInput);
      const box = field<HTMLInputElement>('kc-mcp-client-add-outside');
      expect(box.checked).toBe(true);
      await click(box);

      await click(field('kc-mcp-client-add-submit'));
      const post = http.expectOne((request) => request.method === 'POST');
      expect((post.request.body as { reachesOutside: boolean }).reachesOutside).toBe(false);
      post.flush({ ...CONNECTION, id: 'new' }, { status: 201, statusText: 'Created' });
      await settle(fixture);
      http.expectOne(CONNECTIONS_URL).flush([CONNECTION]);
      http.expectOne(`${CONNECTIONS_URL}/new/tools`).flush([]);
    });

    it('lets the owner change the suggested key and shows the refused fields of a 400', async () => {
      await create();
      const secretInput = await open();
      await fill(secretInput);
      typeInto(field<HTMLInputElement>('kc-mcp-client-add-key'), 'mine');
      typeInto(field<HTMLInputElement>('kc-mcp-client-add-name'), 'Other name');
      await settle(fixture);
      expect(field<HTMLInputElement>('kc-mcp-client-add-key').value).toBe('mine');

      await click(field('kc-mcp-client-add-submit'));
      http.expectOne(CONNECTIONS_URL).flush({ errors: { BaseUrl: ['x'], Token: ['y'] } }, { status: 400, statusText: 'Bad Request' });
      await settle(fixture);

      expect(textOf(field('kc-mcp-client-add-address-error'))).not.toBe('');
      expect(textOf(field('kc-mcp-client-add-token-error'))).not.toBe('');
      expect(textOf(field('kc-mcp-client-add-key-error'))).toBe('');
      expect(field('kc-mcp-client-add-panel')).not.toBeNull();
      expect(field<HTMLInputElement>('kc-mcp-client-add-token').value).toBe('');
    });

    it('clears the token field when closed', async () => {
      await create();
      const secretInput = await open();
      await fill(secretInput);

      await click(field('kc-mcp-client-add-close'));

      expect(secretInput.value).toBe('');
      expect(field('kc-mcp-client-add-panel')).toBeNull();
    });

    it('shows the refusal of a full list', async () => {
      await create();
      await fill(await open());
      await click(field('kc-mcp-client-add-submit'));
      http.expectOne(CONNECTIONS_URL).flush({ title: 'TooManyConnections' }, { status: 409, statusText: 'Conflict' });
      await settle(fixture);

      expect(textOf(field('kc-mcp-client-add-error'))).toContain('most connections');
    });

    it('stays silent when the app handles the refusal itself (fresh sign-in)', async () => {
      await create([CONNECTION], handledByTestApp);
      await fill(await open());
      await click(field('kc-mcp-client-add-submit'));
      http.expectOne(CONNECTIONS_URL).flush(APP_HANDLED_BODY, APP_HANDLED_STATUS);
      await settle(fixture);

      expect(textOf(field('kc-mcp-client-add-error'))).toBe('');
      expect(notifier.error).not.toHaveBeenCalled();
      expect(field('kc-mcp-client-add-panel')).not.toBeNull();
    });

    it('shows the optional connection hint only when the app brings it', async () => {
      await create();
      await open();
      expect(field('kc-mcp-client-connection-hint')).toBeNull();
      await click(field('kc-mcp-client-add-close'));

      TestBed.inject(TranslateService).setTranslation('en', { 'mcp-client.app.connection-hint': 'Find the token in the other app.' }, true);
      await click(field('kc-mcp-client-add'));
      expect(textOf(field('kc-mcp-client-connection-hint'))).toBe('Find the token in the other app.');
    });
  });

  it('switches a connection off with its current name', async () => {
    await create();

    await choose('.connection-toggle');
    const put = http.expectOne((request) => request.method === 'PUT' && request.url === CONNECTION_URL);
    expect(put.request.body).toEqual({ name: 'Mail reader', enabled: false });
    put.flush(null);
    http.expectOne(CONNECTIONS_URL).flush([{ ...CONNECTION, enabled: false }]);
    await settle(fixture);

    expect(inRow('.connection-off')).not.toBeNull();
  });

  it('says on each connection that it can pass things on, with the switch on', async () => {
    await create();

    const box = inRow<HTMLInputElement>('.connection-outside input');
    expect(box.checked).toBe(true);
    expect(textOf(inRow('.connection-outside'))).toContain('Can pass things on');
    const explanation = host.querySelector(`#${box.getAttribute('aria-describedby')}`);
    expect(textOf(explanation)).toContain('internet or to other people');
  });

  it('explains the switch once above the list, in view, and ties every switch to that explanation', async () => {
    await create([CONNECTION, { ...CONNECTION, id: 'second', key: 'notes', name: 'Notes' }]);

    const explanation = host.querySelector('#kc-mcp-client-outside-hint') as HTMLElement;
    expect(textOf(host).split('internet or to other people')).toHaveLength(2);
    expect(explanation.closest('details, kc-explanation, .connection-row')).toBeNull();
    const list = host.querySelector('#kc-mcp-client-list') as HTMLElement;
    expect(explanation.compareDocumentPosition(list) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
    const switches = Array.from(host.querySelectorAll<HTMLInputElement>('.connection-outside input'));
    expect(switches).toHaveLength(2);
    for (const box of switches) {
      expect(box.getAttribute('aria-describedby')).toBe(explanation.id);
      expect(textOf(box.parentElement?.querySelector(`label[for="${box.id}"]`) ?? null)).toBe('Can pass things on');
    }
  });

  it('leaves the explanation of the switch out while there is no connection', async () => {
    await create([]);
    expect(host.querySelector('#kc-mcp-client-outside-hint')).toBeNull();
  });

  it('sends the switch the owner turns off and shows it off', async () => {
    await create();

    await click(inRow<HTMLInputElement>('.connection-outside input'));
    const put = http.expectOne((request) => request.method === 'PUT' && request.url === CONNECTION_URL);
    expect(put.request.body).toEqual({ name: 'Mail reader', enabled: true, reachesOutside: false });
    put.flush(null);
    http.expectOne(CONNECTIONS_URL).flush([{ ...CONNECTION, reachesOutside: false }]);
    await settle(fixture);

    expect(inRow<HTMLInputElement>('.connection-outside input').checked).toBe(false);
  });

  it('keeps the switch on when the server refuses to turn it off', async () => {
    await create();

    await click(inRow<HTMLInputElement>('.connection-outside input'));
    http.expectOne((request) => request.method === 'PUT').flush(null, { status: 500, statusText: 'Server Error' });
    await settle(fixture);
    http.match(CONNECTIONS_URL).forEach((call) => call.flush([CONNECTION]));
    await settle(fixture);

    expect(inRow<HTMLInputElement>('.connection-outside input').checked).toBe(true);
  });

  it('keeps a connection that reaches outside off until the proof is given, then switches it on', async () => {
    await create([{ ...CONNECTION, enabled: false }]);
    await choose('.connection-toggle');
    http
      .expectOne((request) => request.method === 'PUT')
      .flush(null, { status: 403, statusText: 'no', headers: { 'X-Kc-Fresh-Sign-In': 'required' } });
    await settle(fixture);
    http.match(CONNECTIONS_URL).forEach((call) => call.flush([{ ...CONNECTION, enabled: false }]));
    http.expectOne('/api/session/second-factor').flush({ totpEnabled: false });
    await settle(fixture);
    expect(inRow('.connection-off')).not.toBeNull();

    typeInto(field<HTMLInputElement>('kc-step-up-password'), 'secret');
    await click(field('kc-step-up-submit'));
    http.expectOne('/api/session/step-up').flush(null);
    await settle(fixture);

    const repeated = http.expectOne((request) => request.method === 'PUT' && request.url === CONNECTION_URL);
    expect(repeated.request.body).toEqual({ name: 'Mail reader', enabled: true });
    repeated.flush(null);
    http.expectOne(CONNECTIONS_URL).flush([CONNECTION]);
    await settle(fixture);
    expect(field('kc-step-up')).toBeNull();
  });

  it('replaces a token after the proof the server asked for', async () => {
    await create();
    await choose('.connection-replace-secret');
    const secret = row().querySelector('.credentials-secret') as HTMLInputElement;
    secret.value = 'new-secret';
    await click(row().querySelector('.credentials-save') as HTMLElement);
    http.expectOne((request) => request.method === 'PUT').flush(null, { status: 403, statusText: 'no', headers: { 'X-Kc-Fresh-Sign-In': 'required' } });
    await settle(fixture);
    http.expectOne('/api/session/second-factor').flush({ totpEnabled: false });
    await settle(fixture);
    typeInto(field<HTMLInputElement>('kc-step-up-password'), 'secret');
    await click(field('kc-step-up-submit'));
    http.expectOne('/api/session/step-up').flush(null);
    await settle(fixture);

    const repeated = http.expectOne((request) => request.method === 'PUT');
    expect(JSON.stringify(repeated.request.body)).toContain('new-secret');
    repeated.flush(null);
    http.expectOne(CONNECTIONS_URL).flush([CONNECTION]);
    await settle(fixture);
  });

  it('drops the new token of a replacement after five minutes without a proof', async () => {
    await create();
    await choose('.connection-replace-secret');
    (row().querySelector('.credentials-secret') as HTMLInputElement).value = 'new-secret';
    vi.useFakeTimers();
    (row().querySelector('.credentials-save') as HTMLElement).click();
    http.expectOne((request) => request.method === 'PUT').flush(null, { status: 403, statusText: 'no', headers: { 'X-Kc-Fresh-Sign-In': 'required' } });
    fixture.detectChanges();
    http.expectOne('/api/session/second-factor').flush({ totpEnabled: false });

    vi.advanceTimersByTime(300_000);
    fixture.detectChanges();
    vi.useRealTimers();

    expect(field('kc-step-up')).toBeNull();
    expect(textOf(field('kc-step-up-lapsed'))).toContain('Nothing was changed');
  });

  it('renames inline with Enter and keeps the switch', async () => {
    await create();

    await choose('.connection-rename');
    const input = inRow<HTMLInputElement>('.rename-input');
    typeInto(input, 'Mails');
    input.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter' }));
    await settle(fixture);
    const put = http.expectOne((request) => request.method === 'PUT' && request.url === CONNECTION_URL);
    expect(put.request.body).toEqual({ name: 'Mails', enabled: true });
    put.flush(null);
    http.expectOne(CONNECTIONS_URL).flush([{ ...CONNECTION, name: 'Mails' }]);
    await settle(fixture);

    expect(inRow('.rename-input')).toBeNull();
    expect(textOf(row())).toContain('Mails');
  });

  it('focuses the name field when renaming starts and saves or cancels it with its own buttons', async () => {
    await create();

    await choose('.connection-rename');
    const input = inRow<HTMLInputElement>('.rename-input');
    expect(document.activeElement).toBe(input);
    await click(inRow('.rename-cancel'));
    expect(inRow('.rename-input')).toBeNull();

    await choose('.connection-rename');
    typeInto(inRow<HTMLInputElement>('.rename-input'), 'Mails');
    await click(inRow('.rename-save'));
    const put = http.expectOne((request) => request.method === 'PUT' && request.url === CONNECTION_URL);
    expect(put.request.body).toEqual({ name: 'Mails', enabled: true });
    put.flush(null);
    http.expectOne(CONNECTIONS_URL).flush([{ ...CONNECTION, name: 'Mails' }]);
    await settle(fixture);
  });

  describe('actions', () => {
    it('puts the actions in their own row below the text: test and tools as icons, the rest in a menu', async () => {
      await create();

      const text = inRow('.connection-text');
      const actions = inRow('.connection-actions');
      expect(text.contains(actions)).toBe(false);
      expect(text.compareDocumentPosition(actions) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
      const icons = Array.from(actions.querySelectorAll<HTMLButtonElement>(':scope > button'));
      expect(icons.map((button) => button.className.split(' ').find((name) => name.startsWith('connection-')))).toEqual([
        'connection-test',
        'connection-tools',
      ]);
      expect(icons.every((button) => (button.getAttribute('aria-label') ?? '').includes('Mail reader'))).toBe(true);
      expect(trigger().getAttribute('aria-haspopup')).toBe('menu');
      expect(trigger().getAttribute('aria-expanded')).toBe('false');
      expect(trigger().getAttribute('aria-label')).toContain('Mail reader');
      expect(menu()).toBeNull();
    });

    it('opens the menu with the trigger, names it, focuses the first item and lists the other actions', async () => {
      await create();

      await click(trigger());

      const list = menu() as HTMLElement;
      expect(list).not.toBeNull();
      expect(trigger().getAttribute('aria-expanded')).toBe('true');
      expect(trigger().getAttribute('aria-controls')).toBe(list.id);
      const items = Array.from(list.querySelectorAll<HTMLButtonElement>('[role="menuitem"]'));
      expect(list.getAttribute('aria-label')).toBe('More actions for "Mail reader"');
      expect(items.map((item) => textOf(item))).toEqual([
        'Read tools again',
        'Switch off',
        'Rename',
        'Replace access key',
        'Change address',
        'Delete',
      ]);
      expect(document.activeElement).toBe(items[0]);
    });

    it('opens with ArrowDown, moves with the arrows, closes with Escape and gives the focus back to the trigger', async () => {
      await create();

      await press(trigger(), 'ArrowDown');
      const items = Array.from((menu() as HTMLElement).querySelectorAll<HTMLButtonElement>('[role="menuitem"]'));
      expect(document.activeElement).toBe(items[0]);
      await press(items[0], 'ArrowDown');
      expect(document.activeElement).toBe(items[1]);
      await press(items[1], 'ArrowUp');
      await press(items[0], 'ArrowUp');
      expect(document.activeElement).toBe(items[items.length - 1]);

      await press(items[items.length - 1], 'Escape');
      expect(menu()).toBeNull();
      expect(trigger().getAttribute('aria-expanded')).toBe('false');
      expect(document.activeElement).toBe(trigger());
    });

    it('closes with Tab and with a click outside', async () => {
      await create();

      await press(trigger(), 'Enter');
      expect(menu()).not.toBeNull();
      await press(document.activeElement as HTMLElement, 'Tab');
      expect(menu()).toBeNull();

      await click(trigger());
      expect(menu()).not.toBeNull();
      await click(field('kc-mcp-client-list-title'));
      expect(menu()).toBeNull();
    });

    it('runs the chosen action and closes the menu', async () => {
      await create();

      await choose('.connection-toggle');

      expect(menu()).toBeNull();
      http.expectOne((request) => request.method === 'PUT' && request.url === CONNECTION_URL).flush(null);
      http.expectOne(CONNECTIONS_URL).flush([CONNECTION]);
      await settle(fixture);
    });

    it('lets a long address and server name wrap as values, not the labels', async () => {
      await create();

      expect(inRow('.connection-address .meta-value').textContent).toBe('http://127.0.0.1:5100');
      expect(inRow('.connection-server .meta-value').textContent).toBe('mail-server 1.2.0');
    });
  });

  it('replaces the token from a password field and clears it on submit', async () => {
    await create();

    await choose('.connection-replace-secret');
    expect(inRow('.credentials-address')).toBeNull();
    const secretInput = inRow<HTMLInputElement>('.credentials-secret');
    expect(secretInput.type).toBe('password');
    secretInput.value = SECRET;
    await click(inRow('.credentials-save'));
    expect(secretInput.value).toBe('');
    const put = http.expectOne((request) => request.method === 'PUT' && request.url === `${CONNECTION_URL}/token`);
    expect(put.request.body).toEqual({ token: SECRET });
    put.flush(null);
    http.expectOne(CONNECTIONS_URL).flush([CONNECTION]);
    await settle(fixture);

    expect(inRow('.credentials-form')).toBeNull();
  });

  it('lets the new token go when the person signs out, typed or kept for the proof', async () => {
    await create();
    const unsaved = (): boolean => TestBed.inject(KcUnsavedInputService).hasUnsavedInput();
    await choose('.connection-replace-secret');
    const secretInput = inRow<HTMLInputElement>('.credentials-secret');
    typeInto(secretInput, SECRET);
    expect(unsaved()).toBe(true);
    TestBed.inject(KcSessionEndService).leave();
    expect([secretInput.value, unsaved()]).toEqual(['', false]);

    typeInto(secretInput, SECRET);
    await click(inRow('.credentials-save'));
    http.expectOne((request) => request.method === 'PUT').flush(null, { status: 403, statusText: 'no', headers: { 'X-Kc-Fresh-Sign-In': 'required' } });
    await settle(fixture);
    http.expectOne('/api/session/second-factor').flush({ totpEnabled: false });
    await settle(fixture);
    expect(field('kc-step-up')).not.toBeNull();
    TestBed.inject(KcSessionEndService).leave();
    await settle(fixture);
    expect(field('kc-step-up')).toBeNull();
  });

  it('changes the address only together with a new token and warns that accepted tools are forgotten', async () => {
    await create();

    await choose('.connection-change-address');
    expect(textOf(inRow('.credentials-warning'))).toContain('forgets');
    const address = inRow<HTMLInputElement>('.credentials-address');
    expect(address.value).toBe('http://127.0.0.1:5100');
    typeInto(address, 'http://127.0.0.1:5300');
    const secretInput = inRow<HTMLInputElement>('.credentials-secret');
    secretInput.value = SECRET;
    await click(inRow('.credentials-save'));
    const put = http.expectOne((request) => request.method === 'PUT' && request.url === `${CONNECTION_URL}/endpoint`);
    expect(put.request.body).toEqual({ baseUrl: 'http://127.0.0.1:5300', token: SECRET });
    put.flush({ errors: { Token: ['x'] } }, { status: 400, statusText: 'Bad Request' });
    await settle(fixture);

    expect(textOf(inRow('.credentials-error'))).not.toBe('');
    expect(inRow<HTMLInputElement>('.credentials-secret').value).toBe('');
    expect(inRow<HTMLInputElement>('.credentials-address').value).toBe('http://127.0.0.1:5300');
  });

  it('tests a connection, shows its status and reloads the list', async () => {
    await create();

    await click(inRow('.connection-test'));
    http
      .expectOne((request) => request.method === 'POST' && request.url === `${CONNECTION_URL}/test`)
      .flush({ status: 'Unauthorized', serverName: null, serverVersion: null, protocolVersion: null, durationMs: 42 });
    await settle(fixture);
    http.expectOne(CONNECTIONS_URL).flush([{ ...CONNECTION, lastStatus: 'Unauthorized' }]);
    await settle(fixture);

    expect(textOf(inRow('.connection-check-result'))).toContain('42');
    expect(textOf(inRow('.connection-status'))).toBe('Access key refused');
  });

  it('deletes after the question and reloads the list', async () => {
    await create();
    mockModal(Promise.resolve(true));

    await choose('.connection-delete');
    await settle(fixture);
    http.expectOne((request) => request.method === 'DELETE' && request.url === CONNECTION_URL).flush(null);
    http.expectOne(CONNECTIONS_URL).flush([]);
    await settle(fixture);

    expect(notifier.success).toHaveBeenCalledWith('mcp-client.deleted');
    expect(field('kc-mcp-client-empty')).not.toBeNull();
  });

  it('moves the focus to the card heading once a delete is confirmed, never onto a destructive button', async () => {
    await create();
    mockModal(Promise.resolve(true));

    await choose('.connection-delete');
    await settle(fixture);
    http.expectOne((request) => request.method === 'DELETE' && request.url === CONNECTION_URL).flush(null);
    http.expectOne(CONNECTIONS_URL).flush([]);
    await settle(fixture);

    expect(document.activeElement).toBe(field('kc-mcp-client-title'));
  });

  it('shows the restriction text and disables the writes when a recovery session tries to delete', async () => {
    await create();
    mockModal(Promise.resolve(true));

    await choose('.connection-delete');
    await settle(fixture);
    http
      .expectOne((request) => request.method === 'DELETE')
      .flush(null, { status: 403, statusText: 'Forbidden', headers: new HttpHeaders({ [RECOVERY_RESTRICTED_HEADER]: RECOVERY_RESTRICTED }) });
    await settle(fixture);

    expect(textOf(field('kc-mcp-client-error'))).toContain('recovery code');
    expect(menu()).toBeNull();
    expect(trigger().disabled).toBe(true);
    expect(inRow<HTMLButtonElement>('.connection-test').disabled).toBe(true);
    expect(field<HTMLButtonElement>('kc-mcp-client-add').disabled).toBe(true);
    expect(inRow<HTMLButtonElement>('.connection-tools').disabled).toBe(false);
  });

  describe('tools panel', () => {
    const openTools = async (tools: readonly McpClientTool[] = [TOOL, WRITE_TOOL, GONE_TOOL]): Promise<void> => {
      await create();
      await click(inRow('.connection-tools'));
      http.expectOne(TOOLS_URL).flush(tools);
      await settle(fixture);
    };
    const toolRow = (toolId: string): HTMLElement => host.querySelector(`.tool-row[data-tool="${toolId}"]`) as HTMLElement;
    const radio = (toolId: string, policy: string): HTMLInputElement =>
      toolRow(toolId).querySelector(`input[type="radio"][value="${policy}"]`) as HTMLInputElement;

    it('opens by itself the tools of the connection the page was led to', async () => {
      configure();
      fixture = TestBed.createComponent(KcMcpClientConnectionsCardComponent);
      fixture.componentRef.setInput('reveal', CONNECTION.id);
      host = fixture.nativeElement as HTMLElement;
      await settle(fixture);
      http.expectOne(SETTINGS_URL).flush(SETTINGS);
      http.expectOne(CONNECTIONS_URL).flush([CONNECTION]);
      await settle(fixture);

      http.expectOne(TOOLS_URL).flush([TOOL]);
      await settle(fixture);

      expect(toolRow('t-new')).not.toBeNull();
    });

    it('shows what the owner decides on and folds the title, the further hints and the schema under Details', async () => {
      await openTools();

      const tool = toolRow('t-new');
      expect(Array.from(tool.querySelectorAll('.tool-head .tool-hint')).map((hint) => textOf(hint))).toEqual(['Only reads']);
      expect(textOf(tool.querySelector('.tool-head'))).not.toContain('Search mail');
      expect(textOf(tool.querySelector('.tool-state'))).toBe('New');
      expect((tool.querySelector('details.tool-description') as HTMLDetailsElement).open).toBe(false);
      const details = tool.querySelector('details.tool-details') as HTMLDetailsElement;
      expect(details.open).toBe(false);
      expect(textOf(details.querySelector('summary'))).toBe('Details');
      expect(textOf(details)).toContain('Search mail');
      expect(textOf(details)).toContain('Running it again changes nothing more');
      expect(textOf(details)).toContain('"query"');
    });

    it('names a tool of a known app in the words of this app, the technical name small beside it', async () => {
      await openTools([{ ...TOOL, knownApp: true }]);

      const tool = toolRow('t-new');
      expect(textOf(tool.querySelector('.tool-label'))).toBe('Search the mail');
      expect(textOf(tool.querySelector('.tool-name'))).toBe('search_mail');
    });

    it.each([
      ['another app that offers a tool of the same name', { ...TOOL, knownApp: false }],
      ['an app that does not say whether it is known', TOOL],
      ['a known app whose tool has no name here', { ...TOOL, name: 'other_tool', knownApp: true }],
      ['a tool named like a property of every object', { ...TOOL, name: 'constructor', knownApp: true }],
    ])('keeps the own name in quotation marks for %s', async (_case, offered) => {
      await openTools([offered]);

      const tool = toolRow('t-new');
      expect(tool.querySelector('.tool-label')).toBeNull();
      expect(textOf(tool.querySelector('.tool-name'))).toBe(`“${offered.name}”`);
    });

    it('shows the effective Off of a new tool with the suggestion beside it and sends the owner\'s pick with the fingerprint', async () => {
      await openTools();
      expect(radio('t-new', 'Off').checked).toBe(true);
      expect(radio('t-new', 'Allowed').checked).toBe(false);
      expect(textOf(toolRow('t-new').querySelector('.tool-suggestion'))).toBe('Suggestion: Allowed');
      const save = toolRow('t-new').querySelector('.tool-save') as HTMLButtonElement;
      expect(save.disabled).toBe(true);

      await click(radio('t-new', 'Allowed'));
      expect(save.disabled).toBe(false);
      expect(textOf(save)).toBe('Accept');
      await click(save);
      const put = http.expectOne((request) => request.method === 'PUT' && request.url === '/api/mcp-client/tools/t-new/policy');
      expect(put.request.body).toEqual({ policy: 'Allowed', fingerprint: 'fp-new' });
      put.flush(null);
      await settle(fixture);
      http.expectOne(TOOLS_URL).flush([{ ...TOOL, state: 'Accepted', policy: 'Allowed', effectivePolicy: 'Allowed' }]);
      http.expectOne(CONNECTIONS_URL).flush([CONNECTION]);
      await settle(fixture);

      expect(textOf(toolRow('t-new').querySelector('.tool-state'))).toBe('Accepted');
    });

    it('never offers Allowed for a tool that may write and says why', async () => {
      await openTools();

      expect(radio('t-write', 'Allowed').disabled).toBe(true);
      expect(radio('t-write', 'Confirm').disabled).toBe(false);
      expect(radio('t-write', 'Off').checked).toBe(true);
      expect(radio('t-write', 'Confirm').checked).toBe(false);
      expect(textOf(toolRow('t-write').querySelector('.tool-suggestion'))).toBe('Suggestion: Ask me each time');
      expect(textOf(toolRow('t-write').querySelector('.tool-allowed-reason'))).toContain('only reads');
      expect(radio('t-new', 'Allowed').disabled).toBe(false);
    });

    it('shows the accepted and the seen description side by side for a changed tool', async () => {
      await openTools();

      const diff = toolRow('t-write').querySelector('.tool-diff') as HTMLElement;
      expect(textOf(diff.querySelector('.tool-diff-accepted'))).toContain('Writes a draft.');
      expect(textOf(diff.querySelector('.tool-diff-seen'))).toContain('Writes a draft now.');
      expect(toolRow('t-new').querySelector('.tool-diff')).toBeNull();
    });

    it('cannot accept a gone tool', async () => {
      await openTools();

      expect(radio('t-gone', 'Confirm').disabled).toBe(true);
      expect(radio('t-gone', 'Allowed').disabled).toBe(true);
      expect(radio('t-gone', 'Off').checked).toBe(true);
      expect(toolRow('t-gone').querySelector('.tool-suggestion')).toBeNull();
    });

    it('cannot accept an unusable tool and says why', async () => {
      await openTools([{ ...TOOL, id: 't-bad', state: 'Unusable', unusableReason: 'SchemaTooLarge', suggestedPolicy: 'Off' }]);

      expect(textOf(toolRow('t-bad').querySelector('.tool-unusable'))).toContain('input schema is too large');
      expect(radio('t-bad', 'Confirm').disabled).toBe(true);
      expect(radio('t-bad', 'Allowed').disabled).toBe(true);
      expect(radio('t-bad', 'Off').checked).toBe(true);
      expect((toolRow('t-bad').querySelector('.tool-save') as HTMLButtonElement).disabled).toBe(true);
    });

    it('reloads the tools and asks to look again when the tool changed meanwhile', async () => {
      await openTools();

      await click(radio('t-write', 'Confirm'));
      await click(toolRow('t-write').querySelector('.tool-save') as HTMLElement);
      http.expectOne('/api/mcp-client/tools/t-write/policy').flush({ title: 'ToolChangedMeanwhile' }, { status: 409, statusText: 'Conflict' });
      await settle(fixture);
      http.expectOne(TOOLS_URL).flush([{ ...WRITE_TOOL, seenFingerprint: 'fp-write-2', description: 'Writes and sends.' }]);
      await settle(fixture);

      expect(textOf(field('kc-mcp-client-tools-error'))).toContain('look again');
      expect(textOf(toolRow('t-write').querySelector('.tool-diff-seen'))).toContain('Writes and sends.');
    });

    it('lets the owner accept a tool again at its setting after the server changed', async () => {
      configure();
      await start();
      http.expectOne(SETTINGS_URL).flush(SETTINGS);
      http.expectOne(CONNECTIONS_URL).flush([{ ...CONNECTION, serverName: 'mail-server-2', serverChanged: true }]);
      await settle(fixture);
      await click(inRow('.connection-tools'));
      http.expectOne(TOOLS_URL).flush([{ ...TOOL, state: 'Accepted', policy: 'Confirm', effectivePolicy: 'Off' }]);
      await settle(fixture);

      expect(toolRow('t-new').querySelector('.tool-not-in-effect')).not.toBeNull();
      expect(radio('t-new', 'Off').checked).toBe(true);
      expect(toolRow('t-new').querySelector('.tool-suggestion')).toBeNull();
      expect(textOf(toolRow('t-new').querySelector('.tool-saved-setting'))).toBe('Saved setting: Ask me each time');
      const save = toolRow('t-new').querySelector('.tool-save') as HTMLButtonElement;
      expect(save.disabled).toBe(true);
      await click(radio('t-new', 'Confirm'));
      expect(save.disabled).toBe(false);
      await click(save);
      const put = http.expectOne('/api/mcp-client/tools/t-new/policy');
      expect(put.request.body).toEqual({ policy: 'Confirm', fingerprint: 'fp-new' });
      put.flush(null);
      await settle(fixture);
      http.expectOne(TOOLS_URL).flush([{ ...TOOL, state: 'Accepted', policy: 'Confirm', effectivePolicy: 'Confirm' }]);
      http.expectOne(CONNECTIONS_URL).flush([CONNECTION]);
      await settle(fixture);
    });

    it('shows the saved setting of an accepted tool that is off for now and never wipes it without a pick', async () => {
      configure();
      await start();
      http.expectOne(SETTINGS_URL).flush(SETTINGS);
      http.expectOne(CONNECTIONS_URL).flush([{ ...CONNECTION, enabled: false }]);
      await settle(fixture);
      await click(inRow('.connection-tools'));
      http.expectOne(TOOLS_URL).flush([{ ...TOOL, state: 'Accepted', policy: 'Confirm', effectivePolicy: 'Off' }]);
      await settle(fixture);

      expect(radio('t-new', 'Off').checked).toBe(true);
      expect(toolRow('t-new').querySelector('.tool-suggestion')).toBeNull();
      expect(textOf(toolRow('t-new').querySelector('.tool-saved-setting'))).toBe('Saved setting: Ask me each time');
      expect((toolRow('t-new').querySelector('.tool-save') as HTMLButtonElement).disabled).toBe(true);
    });

    it('shows the effective policy of an accepted tool and no suggestion', async () => {
      await openTools([{ ...TOOL, state: 'Accepted', policy: 'Allowed', effectivePolicy: 'Allowed' }]);

      expect(radio('t-new', 'Allowed').checked).toBe(true);
      expect(toolRow('t-new').querySelector('.tool-suggestion')).toBeNull();
      expect(toolRow('t-new').querySelector('.tool-saved-setting')).toBeNull();
    });

    it('saves a policy after the proof the server asked for, with the choice kept', async () => {
      await openTools();
      await click(radio('t-new', 'Confirm'));
      await click(toolRow('t-new').querySelector('.tool-save') as HTMLElement);
      http.expectOne('/api/mcp-client/tools/t-new/policy').flush(null, { status: 403, statusText: 'no', headers: { 'X-Kc-Fresh-Sign-In': 'required' } });
      await settle(fixture);
      expect(radio('t-new', 'Confirm').checked).toBe(true);
      http.expectOne('/api/session/second-factor').flush({ totpEnabled: false });
      await settle(fixture);
      typeInto(field<HTMLInputElement>('kc-step-up-password'), 'secret');
      await click(field('kc-step-up-submit'));
      http.expectOne('/api/session/step-up').flush(null);
      await settle(fixture);

      const repeated = http.expectOne('/api/mcp-client/tools/t-new/policy');
      expect(repeated.request.body).toEqual({ policy: 'Confirm', fingerprint: 'fp-new' });
      repeated.flush(null);
      http.match(() => true).forEach((call) => call.flush([]));
      await settle(fixture);
    });

    it('never shows the tools of one connection under another', async () => {
      const other: McpClientConnection = { ...CONNECTION, id: 'other', key: 'notes', name: 'Notes' };
      configure();
      await start();
      http.expectOne(SETTINGS_URL).flush(SETTINGS);
      http.expectOne(CONNECTIONS_URL).flush([CONNECTION, other]);
      await settle(fixture);
      const rows = (): HTMLElement[] => Array.from(host.querySelectorAll<HTMLElement>('.connection-row'));

      await click(rows()[0].querySelector('.connection-tools') as HTMLElement);
      http.expectOne(TOOLS_URL).flush([TOOL]);
      await settle(fixture);
      expect(host.querySelectorAll('.tool-row')).toHaveLength(1);

      await click(rows()[1].querySelector('.connection-tools') as HTMLElement);
      await settle(fixture);
      expect(host.querySelectorAll('.tool-row')).toHaveLength(0);
      http.expectOne(`${CONNECTIONS_URL}/other/tools`).flush('boom', { status: 500, statusText: 'Server Error' });
      await settle(fixture);

      expect(host.querySelectorAll('.tool-row')).toHaveLength(0);
      expect(textOf(field('kc-mcp-client-tools-error'))).not.toBe('');
    });

    it('keeps the pressed command where it is when the list above it closes', async () => {
      await create([CONNECTION, { ...CONNECTION, id: 'other', key: 'notes', name: 'Notes' }]);
      const area = document.createElement('div');
      area.style.overflowY = 'auto';
      Object.defineProperty(area, 'scrollHeight', { value: 2000 });
      Object.defineProperty(area, 'clientHeight', { value: 500 });
      host.replaceWith(area);
      area.append(host);
      const [first, second] = Array.from(host.querySelectorAll<HTMLElement>('.connection-tools'));
      const listHeight = 400;
      second.getBoundingClientRect = () => ({ top: 700 + (host.querySelector(`[data-connection="${ID}"] .tools`) ? listHeight : 0) - area.scrollTop }) as DOMRect;
      await click(first);
      http.expectOne(TOOLS_URL).flush([TOOL]);
      await settle(fixture);
      area.scrollTop = 900;
      const before = second.getBoundingClientRect().top;

      await click(second);
      http.expectOne(`${CONNECTIONS_URL}/other/tools`).flush([]);

      const after = second.getBoundingClientRect().top;
      area.replaceWith(host);

      expect(after).toBe(before);
      expect(area.scrollTop).toBe(900 - listHeight);
      expect(area.style.getPropertyValue('overflow-anchor')).toBe('');
    });

    it('refreshes the tools of the open connection', async () => {
      await openTools();

      await choose('.connection-refresh');
      http
        .expectOne((request) => request.method === 'POST' && request.url === `${CONNECTION_URL}/tools/refresh`)
        .flush({ status: 'Ok', serverName: 'mail-server', serverVersion: '1.2.0', protocolVersion: null, durationMs: 7, tools: [TOOL] });
      await settle(fixture);
      http.expectOne(CONNECTIONS_URL).flush([CONNECTION]);
      http.expectOne(TOOLS_URL).flush([TOOL]);
      await settle(fixture);

      expect(host.querySelectorAll('.tool-row')).toHaveLength(1);
    });
  });

  describe('focus of an opened part', () => {
    it('goes into the first field of the add panel and back to its button when it closes', async () => {
      await create();

      await click(field('kc-mcp-client-add'));
      expect(document.activeElement).toBe(field('kc-mcp-client-add-name'));
      await click(field('kc-mcp-client-add-close'));

      expect(document.activeElement).toBe(field('kc-mcp-client-add'));
    });

    it.each(['.rename-cancel', '.rename-input'])('returns to the menu of the row when renaming ends through %s', async (selector) => {
      await create();

      await choose('.connection-rename');
      const element = inRow(selector);
      if (element.matches('input')) await press(element, 'Escape');
      else await click(element);

      expect(document.activeElement).toBe(trigger());
    });

    it.each([
      ['.connection-replace-secret', '.credentials-secret'],
      ['.connection-change-address', '.credentials-address'],
    ])('goes into the first field after %s and back to the menu on cancel', async (choice, first) => {
      await create();

      await choose(choice);
      expect(document.activeElement).toBe(inRow(first));
      await click(inRow('.credentials-cancel'));

      expect(document.activeElement).toBe(trigger());
    });
  });

  describe('focus during a check', () => {
    const isCheck = (request: { method: string; url: string }): boolean => request.method === 'POST' && request.url.startsWith(`${CONNECTION_URL}/`);
    const start: [string, () => HTMLButtonElement, () => Promise<void>][] = [
      ['test command', () => inRow('.connection-test'), () => click(inRow('.connection-test'))],
      ['menu that read the tools again', trigger, () => choose('.connection-refresh')],
    ];

    it.each(start)('stays on the %s, which only says that it is unavailable and starts no second check', async (_name, command, check) => {
      await create();
      command().focus();

      await check();
      await click(command());
      const during = { locked: command().disabled, unavailable: command().getAttribute('aria-disabled'), focused: document.activeElement === command(), menu: menu() };
      http.expectOne(isCheck).flush('boom', { status: 500, statusText: 'Server Error' });
      await settle(fixture);

      expect(during).toEqual({ locked: false, unavailable: 'true', focused: true, menu: null });
      expect(command().getAttribute('aria-disabled')).toBeNull();
      expect(document.activeElement).toBe(command());
    });

    it.each(start)('is still on the %s once the check is answered and the list is read again', async (_name, command, check) => {
      await create();
      command().focus();
      const pressed = command();

      await check();
      http.expectOne(isCheck).flush({ status: 'Ok', serverName: 'mail-server', serverVersion: '1.2.0', protocolVersion: null, durationMs: 7, tools: [] });
      await settle(fixture);
      http.expectOne(CONNECTIONS_URL).flush([{ ...CONNECTION, lastCheckedUtc: '2026-12-03T10:00:00Z' }]);
      await settle(fixture);

      expect(command()).toBe(pressed);
      expect(document.activeElement).toBe(pressed);
    });

    it('starts no second check while Enter is still held after the answer, but one when it is pressed again', async () => {
      await create();
      const command = inRow<HTMLButtonElement>('.connection-test');
      command.focus();
      const answer = async (): Promise<void> => {
        http.expectOne(isCheck).flush('boom', { status: 500, statusText: 'Server Error' });
        await settle(fixture);
      };

      pressEnter(command);
      await answer();
      pressEnter(command, true);
      await settle(fixture);
      const held = http.match(isCheck);
      held.forEach((request) => request.flush(null));
      await settle(fixture);
      expect(held).toHaveLength(0);

      pressEnter(command);
      await answer();
    });

    it.each(['Enter', ' ', 'ArrowDown', 'ArrowUp'])('opens the menu with the key "%s" after a check, and not while it runs', async (key) => {
      await create();
      await click(inRow('.connection-test'));
      await press(trigger(), key);
      const during = menu();
      http.expectOne(isCheck).flush('boom', { status: 500, statusText: 'Server Error' });
      await settle(fixture);

      await press(trigger(), key);

      expect(during).toBeNull();
      expect(menu()?.contains(document.activeElement)).toBe(true);
    });

    it('leaves the commands locked while something else is written', async () => {
      await create();

      await choose('.connection-toggle');
      const locked = [inRow<HTMLButtonElement>('.connection-test').disabled, trigger().disabled];
      http.expectOne((request) => request.method === 'PUT').flush(null);
      http.expectOne(CONNECTIONS_URL).flush([CONNECTION]);

      expect(locked).toEqual([true, true]);
    });
  });

  describe('focus after a finished write', () => {
    it('returns to the menu of the row once a new name is saved', async () => {
      await create();
      await choose('.connection-rename');
      typeInto(inRow<HTMLInputElement>('.rename-input'), 'Mails');

      await click(inRow('.rename-save'));
      http.expectOne((request) => request.method === 'PUT').flush(null);
      http.expectOne(CONNECTIONS_URL).flush([{ ...CONNECTION, name: 'Mails' }]);
      await settle(fixture);

      expect(document.activeElement).toBe(trigger());
    });

    it('returns to the menu of the row once a new secret is saved', async () => {
      await create();
      await choose('.connection-replace-secret');
      inRow<HTMLInputElement>('.credentials-secret').value = SECRET;

      await click(inRow('.credentials-save'));
      http.expectOne((request) => request.method === 'PUT').flush(null);
      http.expectOne(CONNECTIONS_URL).flush([CONNECTION]);
      await settle(fixture);

      expect(document.activeElement).toBe(trigger());
    });

    it('returns to the add button once a connection is added', async () => {
      await create();
      await click(field('kc-mcp-client-add'));
      typeInto(field<HTMLInputElement>('kc-mcp-client-add-name'), 'Mail Reader 2');
      typeInto(field<HTMLInputElement>('kc-mcp-client-add-address'), 'http://127.0.0.1:5200');
      field<HTMLInputElement>('kc-mcp-client-add-token').value = SECRET;

      await click(field('kc-mcp-client-add-submit'));
      http.expectOne((request) => request.method === 'POST').flush(CONNECTION);
      http.expectOne(CONNECTIONS_URL).flush([CONNECTION]);
      http.expectOne(TOOLS_URL).flush([]);
      await settle(fixture);

      expect(document.activeElement).toBe(field('kc-mcp-client-add'));
    });
  });

  describe('choosing after connecting', () => {
    const listed: McpClientTool = { ...TOOL, id: 't-listed', name: 'list_drafts', onReadingList: true, seenFingerprint: 'fp-listed' };
    const second: McpClientTool = { ...listed, id: 't-second', name: 'get_draft', seenFingerprint: 'fp-second' };
    const hintOnly: McpClientTool = { ...TOOL, id: 't-hint', name: 'read_other', onReadingList: false };

    const connect = async (tools: readonly McpClientTool[], connection: McpClientConnection = CONNECTION): Promise<void> => {
      await create([]);
      await click(field('kc-mcp-client-add'));
      typeInto(field<HTMLInputElement>('kc-mcp-client-add-name'), CONNECTION.name);
      typeInto(field<HTMLInputElement>('kc-mcp-client-add-address'), CONNECTION.baseUrl);
      field<HTMLInputElement>('kc-mcp-client-add-token').value = SECRET;
      await click(field('kc-mcp-client-add-submit'));
      http.expectOne((request) => request.method === 'POST').flush(connection);
      http.expectOne(CONNECTIONS_URL).flush([connection]);
      http.expectOne(TOOLS_URL).flush(tools);
      await settle(fixture);
    };

    const namedTools = (): string[] => Array.from(host.querySelectorAll('.tool-allow-list code'), (name) => name.textContent!.trim().replace(/^\u201c|\u201d$/g, ''));

    const button = (): HTMLButtonElement | null => host.querySelector('.tool-allow-reading');

    it('opens the tools of the new connection and asks what may be done', async () => {
      await connect([listed]);

      expect(textOf(host.querySelector('.tools-title')!)).toContain('Choose what');
      expect(button()).not.toBeNull();
    });

    it('allows only the listed reading tools, one call each', async () => {
      await connect([listed, hintOnly, second, WRITE_TOOL]);

      await click(button()!);
      for (const tool of [listed, second]) {
        const request = http.expectOne(`/api/mcp-client/tools/${tool.id}/policy`);
        expect(request.request.body).toEqual({ policy: 'Allowed', fingerprint: tool.seenFingerprint });
        request.flush(null);
        http.expectOne(CONNECTIONS_URL).flush([CONNECTION]);
        http.expectOne(TOOLS_URL).flush([listed, hintOnly, second, WRITE_TOOL]);
        await settle(fixture);
      }

      http.expectNone((request) => request.url.endsWith('/policy'));
      expect(notifier.success).toHaveBeenLastCalledWith('common.saved');
    });

    const acceptedAs = (policy: 'Off' | 'Confirm'): McpClientTool => ({
      ...listed,
      id: `t-${policy}`,
      name: `accepted_${policy.toLowerCase()}`,
      state: 'Accepted',
      policy,
      effectivePolicy: policy,
    });
    const changed: McpClientTool = { ...listed, id: 't-changed', name: 'changed_tool', state: 'Changed' };

    it.each([
      ['a changed tool', changed],
      ['a tool the owner switched off', acceptedAs('Off')],
      ['a tool the owner set to ask', acceptedAs('Confirm')],
      ['a new tool with a stored choice to ask', { ...listed, policy: 'Confirm' as const }],
    ])('offers no button for %s', async (_case, tool) => {
      await connect([tool]);

      expect(button()).toBeNull();
      expect(namedTools()).toEqual([]);
    });

    it('offers no button when another server answers', async () => {
      await connect([listed, second], { ...CONNECTION, serverName: 'renamed-server', serverChanged: true });

      expect(button()).toBeNull();
    });

    it('names the tools the button will allow, and only those are sent', async () => {
      await connect([listed, changed, acceptedAs('Off'), acceptedAs('Confirm'), hintOnly]);

      expect(namedTools()).toEqual(['list_drafts']);
      expect(host.querySelector('details.tool-allow-list')).toBeNull();
      expect(button()!.getAttribute('aria-describedby')).toBe(host.querySelector('.tool-allow-list')!.id);
      await click(button()!);
      const request = http.expectOne(`/api/mcp-client/tools/${listed.id}/policy`);
      request.flush(null);
      http.expectOne(CONNECTIONS_URL).flush([CONNECTION]);
      http.expectOne(TOOLS_URL).flush([]);
      await settle(fixture);
      http.expectNone((other) => other.url.endsWith('/policy'));
    });

    it('names a known tool in words before the click that allows it', async () => {
      await connect([{ ...listed, knownApp: true }]);

      expect(textOf(host.querySelector('.tool-allow-list .tool-label'))).toBe('List drafts');
      expect(namedTools()).toEqual(['list_drafts']);
    });

    it('folds a long list of names', async () => {
      const many = Array.from({ length: 6 }, (_, index) => ({ ...listed, id: `t-${index}`, name: `list_${index}` }));

      await connect(many);

      expect(host.querySelector('details.tool-allow-list summary')).not.toBeNull();
      expect(namedTools()).toEqual(many.map((tool) => tool.name));
    });

    it('leaves out a tool the owner picked something else for without saving yet', async () => {
      await connect([listed, second]);

      await click(host.querySelector<HTMLInputElement>(`[data-tool="${second.id}"] input[value="Confirm"]`)!);

      expect(namedTools()).toEqual(['list_drafts']);
    });

    const proveAfterRefusal = async (beforeProof: () => Promise<void>): Promise<void> => {
      await click(button()!);
      http
        .expectOne(`/api/mcp-client/tools/${listed.id}/policy`)
        .flush(null, { status: 403, statusText: 'no', headers: { 'X-Kc-Fresh-Sign-In': 'required' } });
      await settle(fixture);
      http.expectOne('/api/session/second-factor').flush({ totpEnabled: false });
      await settle(fixture);
      await beforeProof();
      typeInto(field<HTMLInputElement>('kc-step-up-password'), 'secret');
      await click(field('kc-step-up-submit'));
      http.expectOne('/api/session/step-up').flush(null);
      await settle(fixture);
    };

    const pick = (tool: McpClientTool, policy: 'Off' | 'Confirm'): Promise<void> =>
      click(host.querySelector<HTMLInputElement>(`[data-tool="${tool.id}"] input[value="${policy}"]`)!);

    it('repeats the refused tool after the proof and goes on with the next', async () => {
      await connect([listed, second]);

      await proveAfterRefusal(async () => undefined);
      for (const tool of [listed, second]) {
        http.expectOne(`/api/mcp-client/tools/${tool.id}/policy`).flush(null);
        http.expectOne(CONNECTIONS_URL).flush([CONNECTION]);
        http.expectOne(TOOLS_URL).flush([listed, second]);
        await settle(fixture);
      }

      expect(notifier.success).toHaveBeenLastCalledWith('common.saved');
    });

    it('leaves out the refused tool when the owner picks something else while the proof is asked', async () => {
      await connect([listed, second]);

      await proveAfterRefusal(() => pick(listed, 'Confirm'));

      http.expectNone(`/api/mcp-client/tools/${listed.id}/policy`);
      http.expectOne(`/api/mcp-client/tools/${second.id}/policy`).flush(null);
      http.expectOne(CONNECTIONS_URL).flush([CONNECTION]);
      http.expectOne(TOOLS_URL).flush([listed, second]);
      await settle(fixture);
      http.expectNone((request) => request.url.endsWith('/policy'));
    });

    it('sends nothing and reports nothing saved when the refused tool was the only one and no longer qualifies', async () => {
      await connect([listed]);

      await proveAfterRefusal(() => pick(listed, 'Confirm'));

      http.expectNone((request) => request.url.endsWith('/policy'));
      expect(notifier.success).not.toHaveBeenCalledWith('common.saved');
    });

    it('offers no button for an app whose tools are not on a list', async () => {
      await connect([hintOnly]);

      expect(button()).toBeNull();
    });
  });


  describe('unsaved input', () => {
    const unsaved = (): boolean => TestBed.inject(KcUnsavedInputService).hasUnsavedInput();

    it('reports a changed name in the rename field, not an untouched one', async () => {
      await create();
      await choose('.connection-rename');
      expect(unsaved()).toBe(false);

      typeInto(inRow<HTMLInputElement>('.rename-input'), 'Other name');
      expect(unsaved()).toBe(true);
    });

    it('reports the add panel once something was typed, also into the token field', async () => {
      await create();
      await click(field('kc-mcp-client-add'));
      expect(unsaved()).toBe(false);

      typeInto(field<HTMLInputElement>('kc-mcp-client-add-token'), SECRET);
      expect(unsaved()).toBe(true);

      await click(field('kc-mcp-client-add-close'));
      expect(unsaved()).toBe(false);
    });

    it('reports the credentials form once something was typed', async () => {
      await create();
      await choose('.connection-replace-secret');
      expect(unsaved()).toBe(false);

      typeInto(inRow<HTMLInputElement>('.credentials-secret'), SECRET);
      expect(unsaved()).toBe(true);
    });

    it('forgets the add panel once every field is emptied again', async () => {
      await create();
      await click(field('kc-mcp-client-add'));

      for (const id of ['kc-mcp-client-add-name', 'kc-mcp-client-add-key', 'kc-mcp-client-add-address', 'kc-mcp-client-add-token']) {
        typeInto(field<HTMLInputElement>(id), 'abc');
        expect(unsaved(), id).toBe(true);
        typeInto(field<HTMLInputElement>(id), '');
        expect(unsaved(), id).toBe(false);
      }
    });

    it('reports the add panel while a save runs and after a failed one only for input that is still there', async () => {
      await create();
      await click(field('kc-mcp-client-add'));
      typeInto(field<HTMLInputElement>('kc-mcp-client-add-token'), SECRET);
      await click(field('kc-mcp-client-add-submit'));
      expect(unsaved()).toBe(true);
      http
        .expectOne((request) => request.method === 'POST' && request.url === CONNECTIONS_URL)
        .flush({}, { status: 500, statusText: 'Server Error' });
      await settle(fixture);
      expect(unsaved()).toBe(false);

      typeInto(field<HTMLInputElement>('kc-mcp-client-add-name'), 'Mail Reader 2');
      await click(field('kc-mcp-client-add-submit'));
      http
        .expectOne((request) => request.method === 'POST' && request.url === CONNECTIONS_URL)
        .flush({}, { status: 500, statusText: 'Server Error' });
      await settle(fixture);
      expect(unsaved()).toBe(true);
    });

    it('forgets the token of the credentials form once it is emptied or was cleared by a failed save', async () => {
      await create();
      await choose('.connection-replace-secret');
      typeInto(inRow<HTMLInputElement>('.credentials-secret'), SECRET);
      typeInto(inRow<HTMLInputElement>('.credentials-secret'), '');
      expect(unsaved()).toBe(false);

      typeInto(inRow<HTMLInputElement>('.credentials-secret'), SECRET);
      await click(inRow('.credentials-save'));
      expect(unsaved()).toBe(true);
      http.expectOne(`${CONNECTION_URL}/token`).flush({}, { status: 500, statusText: 'Server Error' });
      await settle(fixture);
      expect(unsaved()).toBe(false);
    });

    it('reports a changed address until it is restored or emptied, also after a failed save', async () => {
      await create();
      await choose('.connection-change-address');
      const address = (): HTMLInputElement => inRow<HTMLInputElement>('.credentials-address');
      expect(unsaved()).toBe(false);

      typeInto(address(), '');
      expect(unsaved()).toBe(false);
      typeInto(address(), CONNECTION.baseUrl);
      expect(unsaved()).toBe(false);
      typeInto(address(), 'http://127.0.0.1:5300');
      expect(unsaved()).toBe(true);

      await click(inRow('.credentials-save'));
      http.expectOne(`${CONNECTION_URL}/endpoint`).flush({}, { status: 500, statusText: 'Server Error' });
      await settle(fixture);
      expect(unsaved()).toBe(true);
    });

    it('reports a tool choice that is not saved', async () => {
      await create();
      await click(inRow('.connection-tools'));
      http.expectOne(TOOLS_URL).flush([TOOL]);
      await settle(fixture);
      expect(unsaved()).toBe(false);

      await click(host.querySelector('input[value="Confirm"]') as HTMLInputElement);
      expect(unsaved()).toBe(true);
    });
  });
});
