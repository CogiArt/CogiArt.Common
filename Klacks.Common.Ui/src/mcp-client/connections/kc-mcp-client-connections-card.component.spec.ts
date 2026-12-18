// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpHeaders, provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { NgbModal, NgbModalRef } from '@ng-bootstrap/ng-bootstrap';
import { TranslateService } from '@ngx-translate/core';
import type { Mock } from 'vitest';
import { RECOVERY_RESTRICTED, RECOVERY_RESTRICTED_HEADER } from '../../core';
import { settle, textOf, typeInto } from '../../testing/dom.testing';
import { APP_HANDLED_BODY, APP_HANDLED_STATUS, handledByTestApp } from '../../testing/handled-by-app.testing';
import { kcTestConfig } from '../../testing/kc-test-config.testing';
import { kcTestTranslation, useEnglish } from '../../testing/kc-translation.testing';
import { McpClientConnection } from '../shared/mcp-client-connection.interface';
import { McpClientSettings } from '../shared/mcp-client-settings.interface';
import { McpClientTool } from '../shared/mcp-client-tool.interface';
import { KcMcpClientConnectionsCardComponent } from './kc-mcp-client-connections-card.component';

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
  toolCounts: { accepted: 2, new: 1, changed: 1, gone: 0, unusable: 0 },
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
      ],
    });
    useEnglish();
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
  const mockModal = (result: Promise<unknown>) =>
    vi
      .spyOn(TestBed.inject(NgbModal), 'open')
      .mockReturnValue({ componentInstance: { configure: vi.fn() }, result, dismiss: vi.fn() } as unknown as NgbModalRef);

  afterEach(() => {
    http.verify();
    TestBed.resetTestingModule();
  });

  it('always shows the data-flow notice, also when both reads fail', async () => {
    configure();
    await start();
    http.expectOne(SETTINGS_URL).flush('boom', { status: 500, statusText: 'Server Error' });
    http.expectOne(CONNECTIONS_URL).flush('boom', { status: 500, statusText: 'Server Error' });
    await settle(fixture);

    const note = field('kc-mcp-client-data-flow');
    expect(note.getAttribute('role')).toBe('note');
    expect(textOf(note)).toContain('through your AI provider');
    expect(field('kc-mcp-client-load-error')).not.toBeNull();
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
    expect(inRow('.connection-server-changed')).toBeNull();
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
      expect(post.request.body).toEqual({ key: 'mailreader2', name: 'Mail Reader 2', baseUrl: 'http://127.0.0.1:5200', token: SECRET });
      post.flush({ ...CONNECTION, id: 'new' }, { status: 201, statusText: 'Created' });
      await settle(fixture);
      http.expectOne(CONNECTIONS_URL).flush([CONNECTION]);
      await settle(fixture);

      expect(field('kc-mcp-client-add-panel')).toBeNull();
      expect(notifier.success).toHaveBeenCalledWith('mcp-client.added');
      expect(textOf(host)).not.toContain(SECRET);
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

    await click(inRow('.connection-toggle'));
    const put = http.expectOne((request) => request.method === 'PUT' && request.url === CONNECTION_URL);
    expect(put.request.body).toEqual({ name: 'Mail reader', enabled: false });
    put.flush(null);
    http.expectOne(CONNECTIONS_URL).flush([{ ...CONNECTION, enabled: false }]);
    await settle(fixture);

    expect(inRow('.connection-off')).not.toBeNull();
  });

  it('renames inline with Enter and keeps the switch', async () => {
    await create();

    await click(inRow('.connection-rename'));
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

  it('replaces the token from a password field and clears it on submit', async () => {
    await create();

    await click(inRow('.connection-replace-secret'));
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

  it('changes the address only together with a new token and warns that accepted tools are forgotten', async () => {
    await create();

    await click(inRow('.connection-change-address'));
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
    expect(textOf(inRow('.connection-status'))).toBe('Token refused');
  });

  it('deletes after the question and reloads the list', async () => {
    await create();
    mockModal(Promise.resolve(true));

    await click(inRow('.connection-delete'));
    await settle(fixture);
    http.expectOne((request) => request.method === 'DELETE' && request.url === CONNECTION_URL).flush(null);
    http.expectOne(CONNECTIONS_URL).flush([]);
    await settle(fixture);

    expect(notifier.success).toHaveBeenCalledWith('mcp-client.deleted');
    expect(field('kc-mcp-client-empty')).not.toBeNull();
  });

  it('shows the restriction text and disables the writes when a recovery session tries to delete', async () => {
    await create();
    mockModal(Promise.resolve(true));

    await click(inRow('.connection-delete'));
    await settle(fixture);
    http
      .expectOne((request) => request.method === 'DELETE')
      .flush(null, { status: 403, statusText: 'Forbidden', headers: new HttpHeaders({ [RECOVERY_RESTRICTED_HEADER]: RECOVERY_RESTRICTED }) });
    await settle(fixture);

    expect(textOf(field('kc-mcp-client-error'))).toContain('recovery code');
    expect(inRow<HTMLButtonElement>('.connection-delete').disabled).toBe(true);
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

    it('shows name, title, hints, state and the collapsed description and schema', async () => {
      await openTools();

      const tool = toolRow('t-new');
      expect(textOf(tool.querySelector('.tool-name'))).toBe('search_mail');
      expect(textOf(tool.querySelector('.tool-title'))).toBe('Search mail');
      expect(Array.from(tool.querySelectorAll('.tool-hint')).map((hint) => textOf(hint))).toEqual(['Only reads', 'Repeatable']);
      expect(textOf(tool.querySelector('.tool-state'))).toBe('New');
      expect((tool.querySelector('details.tool-description') as HTMLDetailsElement).open).toBe(false);
      expect(textOf(tool.querySelector('details.tool-schema'))).toContain('"query"');
    });

    it('preselects the suggested policy for a new tool and sends it with the fingerprint the owner saw', async () => {
      await openTools();
      expect(radio('t-new', 'Allowed').checked).toBe(true);

      await click(toolRow('t-new').querySelector('.tool-save') as HTMLElement);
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
      expect(radio('t-write', 'Confirm').checked).toBe(true);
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
      expect(radio('t-new', 'Confirm').checked).toBe(true);
      const save = toolRow('t-new').querySelector('.tool-save') as HTMLButtonElement;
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

    it('refreshes the tools of the open connection', async () => {
      await openTools();

      await click(inRow('.connection-refresh'));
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
});
