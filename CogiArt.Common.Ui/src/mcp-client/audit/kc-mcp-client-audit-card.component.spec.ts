// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { settle, textOf, typeInto } from '../../testing/dom.testing';
import { kcTestConfig } from '../../testing/kc-test-config.testing';
import { kcTestTranslation, useEnglish } from '../../testing/kc-translation.testing';
import { TranslateService } from '@ngx-translate/core';
import { KC_MCP_TOOL_NAME_KEYS } from '../shared/kc-mcp-tool-name-keys.token';
import { McpClientAuditEntry } from '../shared/mcp-client-audit-entry.interface';
import { KcMcpClientAuditCardComponent } from './kc-mcp-client-audit-card.component';

const CONNECTIONS_URL = '/api/mcp-client/connections';
const auditUrl = (page: number, connectionId?: string): string =>
  `/api/mcp-client/audit?page=${page}&pageSize=20${connectionId ? `&connectionId=${connectionId}` : ''}`;
const ENTRY: McpClientAuditEntry = {
  id: 1,
  occurredUtc: '2026-12-18T09:00:00Z',
  kind: 'Call',
  connectionId: 'c1',
  connectionName: 'Mail reader',
  toolName: 'search_mail',
  runId: 'r1',
  outcome: 'Ok',
  policy: 'Allowed',
  durationMs: 123,
  requestBytes: 456,
  responseBytes: 7890,
  argumentsHmac: 'abcdef0123456789',
  resultHmac: '0011223344556677',
};

describe('KcMcpClientAuditCardComponent', () => {
  let fixture: ComponentFixture<KcMcpClientAuditCardComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;

  const create = async (toolNames?: Readonly<Record<string, string>>): Promise<void> => {
    TestBed.configureTestingModule({
      imports: [KcMcpClientAuditCardComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        kcTestConfig(),
        kcTestTranslation(),
        ...(toolNames ? [{ provide: KC_MCP_TOOL_NAME_KEYS, useValue: toolNames }] : []),
      ],
    });
    useEnglish();
    TestBed.inject(TranslateService).setTranslation('en', { 'test.tool.search-mail': 'Search the mail' }, true);
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(KcMcpClientAuditCardComponent);
    host = fixture.nativeElement as HTMLElement;
    await settle(fixture);
    http.expectOne(CONNECTIONS_URL).flush([{ id: 'c1', name: 'Mail reader' }, { id: 'c2', name: 'Notes' }]);
    await settle(fixture);
  };

  const rows = (): string[] => Array.from(host.querySelectorAll('.audit-row')).map((row) => textOf(row));
  const button = (id: string): HTMLButtonElement => host.querySelector(`#${id}`) as HTMLButtonElement;

  afterEach(() => {
    http.verify();
    TestBed.resetTestingModule();
  });

  it('shows each row with kind, outcome, sizes and only the first 8 characters of each HMAC', async () => {
    await create();
    http.expectOne(auditUrl(1)).flush({
      items: [
        ENTRY,
        { ...ENTRY, id: 2, kind: 'Test', toolName: null, outcome: 'Unauthorized', argumentsHmac: null, resultHmac: null, requestBytes: null, responseBytes: null },
        { ...ENTRY, id: 3, kind: 'ConnectionAdded', toolName: null, outcome: null },
        { ...ENTRY, id: 4, kind: 'SomethingNew', outcome: 'Strange' },
      ],
      total: 4,
    });
    await settle(fixture);

    const shown = rows();
    expect(shown).toHaveLength(4);
    expect(shown[0]).toContain('Mail reader');
    expect(shown[0]).toContain('search_mail');
    expect(shown[0]).toContain('Tool call');
    expect(shown[0]).toContain('Done');
    expect(shown[0]).toContain('123');
    expect(shown[0]).toContain('456');
    expect(shown[0]).toContain('7890');
    expect(shown[0]).toContain('abcdef01');
    expect(shown[0]).not.toContain('abcdef012');
    expect(shown[0]).toContain('00112233');
    expect(shown[1]).toContain('Test');
    expect(shown[1]).toContain('Access key refused');
    expect(shown[2]).toContain('Connection added');
    expect(shown[3]).toContain('Other event');
    expect(shown[3]).toContain('Strange');
  });

  it('names the app in the row itself, also for a deleted connection, and leaves no gap without a name', async () => {
    await create();
    http.expectOne(auditUrl(1)).flush({
      items: [
        { ...ENTRY, kind: 'ConnectionRemoved', toolName: null, outcome: null, connectionId: 'gone', connectionName: 'Old calendar' },
        { ...ENTRY, id: 2, connectionId: null, connectionName: 'Old calendar' },
        { ...ENTRY, id: 3, connectionId: null, connectionName: '' },
      ],
      total: 3,
    });
    await settle(fixture);

    const [removed, call, unnamed] = Array.from(host.querySelectorAll<HTMLElement>('#kc-mcp-client-audit-list > .audit-row'));
    expect(textOf(removed.querySelector('.audit-head .audit-connection'))).toBe('Old calendar');
    expect(textOf(call.querySelector('.audit-head .audit-connection'))).toBe('Old calendar');
    expect(unnamed.querySelector('.audit-connection')).toBeNull();
  });

  it('shortens the hashed key of an unknown tool in the first line', async () => {
    await create();
    const hashed = `hmac:${'ab'.repeat(32)}`;
    http.expectOne(auditUrl(1)).flush({ items: [{ ...ENTRY, toolName: hashed, outcome: 'ToolUnknown' }], total: 1 });
    await settle(fixture);

    const head = host.querySelector('#kc-mcp-client-audit-list > .audit-row .audit-head') as HTMLElement;
    expect(textOf(head.querySelector('.audit-tool'))).toBe('hmac:abababab');
  });

  it('lists each entry with time, tool and outcome in its first line and the rest collapsed', async () => {
    await create();
    http.expectOne(auditUrl(1)).flush({
      items: [
        ENTRY,
        {
          ...ENTRY,
          id: 2,
          kind: 'ConnectionAdded',
          toolName: null,
          runId: null,
          outcome: null,
          policy: null,
          requestBytes: null,
          responseBytes: null,
          argumentsHmac: null,
          resultHmac: null,
        },
        { ...ENTRY, id: 3, kind: 'PolicyChanged', outcome: null, policy: 'Confirm', argumentsHmac: null, resultHmac: null },
      ],
      total: 3,
    });
    await settle(fixture);

    expect(host.querySelector('table')).toBeNull();
    const [call, added, changed] = Array.from(host.querySelectorAll<HTMLElement>('#kc-mcp-client-audit-list > .audit-row'));
    const head = call.querySelector('.audit-head') as HTMLElement;
    expect(head.querySelector('.audit-time')).not.toBeNull();
    expect(textOf(head.querySelector('.audit-tool'))).toBe('“search_mail”');
    expect(textOf(head.querySelector('.audit-outcome'))).toBe('Done');
    expect(textOf(head.querySelector('.audit-connection'))).toBe('Mail reader');
    const details = call.querySelector('details.audit-details') as HTMLDetailsElement;
    expect(details.open).toBe(false);
    expect(textOf(details)).toContain('Mail reader');
    expect(textOf(details)).toContain('abcdef01');
    expect(textOf(details)).toContain('Allowed');

    expect(textOf(added.querySelector('.audit-head'))).toContain('Connection added');
    expect(added.querySelector('.audit-head .audit-tool')).toBeNull();
    expect(Array.from(added.querySelectorAll('code')).some((code) => textOf(code) === '–')).toBe(false);
    expect(textOf(added.querySelector('.audit-details .audit-tool-empty'))).toBe('–');
    expect(added.querySelectorAll('.audit-details .audit-empty').length).toBeGreaterThan(0);

    expect(textOf(changed.querySelector('.audit-head .audit-tool'))).toBe('“search_mail”');
    expect(textOf(changed.querySelector('.audit-head .audit-kind'))).toBe('Tool setting changed');
    expect(changed.querySelector('.audit-head .audit-outcome')).toBeNull();
    expect(textOf(call.querySelector('.audit-head'))).not.toContain('Tool call');
  });

  it('shows an unknown outcome translated with the notice naming the connection, and no notice on other rows', async () => {
    await create();
    http.expectOne(auditUrl(1)).flush({
      items: [{ ...ENTRY, kind: 'ConfirmationGiven', toolName: 'send_mail', outcome: 'OutcomeUnknown', policy: 'Confirm', resultHmac: null }, { ...ENTRY, id: 2 }],
      total: 2,
    });
    await settle(fixture);

    const [unknown, done] = Array.from(host.querySelectorAll<HTMLElement>('#kc-mcp-client-audit-list > .audit-row'));
    expect(textOf(unknown.querySelector('.audit-head .audit-outcome'))).toBe('Result unknown: may have been carried out');
    expect(textOf(unknown.querySelector('.audit-unknown'))).toBe(
      'The call to Mail reader may have been carried out, but its result is unknown. It is not repeated; check in Mail reader whether it happened.',
    );
    expect(done.querySelector('.audit-unknown')).toBeNull();
  });

  it('pages with the total and filters by connection from page 1', async () => {
    await create();
    http.expectOne(auditUrl(1)).flush({ items: Array.from({ length: 20 }, (_, index) => ({ ...ENTRY, id: index })), total: 25 });
    await settle(fixture);
    expect(button('kc-mcp-client-audit-newer').disabled).toBe(true);
    expect(textOf(host.querySelector('#kc-mcp-client-audit-page'))).toContain('1');

    button('kc-mcp-client-audit-older').click();
    await settle(fixture);
    http.expectOne(auditUrl(2)).flush({ items: [ENTRY], total: 25 });
    await settle(fixture);
    expect(button('kc-mcp-client-audit-older').disabled).toBe(true);
    expect(button('kc-mcp-client-audit-newer').disabled).toBe(false);

    typeInto(host.querySelector('#kc-mcp-client-audit-filter') as HTMLSelectElement, 'c2');
    await settle(fixture);
    http.expectOne(auditUrl(1, 'c2')).flush({ items: [], total: 0 });
    await settle(fixture);
    expect(host.querySelector('#kc-mcp-client-audit-empty')).not.toBeNull();

    typeInto(host.querySelector('#kc-mcp-client-audit-filter') as HTMLSelectElement, '');
    await settle(fixture);
    http.expectOne(auditUrl(1)).flush({ items: [ENTRY], total: 1 });
  });

  describe('routine checks', () => {
    const check = (id: number, outcome: string): McpClientAuditEntry => ({ ...ENTRY, id, kind: 'RefreshTools', toolName: null, outcome });
    const toggle = (): HTMLInputElement => host.querySelector('#kc-mcp-client-audit-routine') as HTMLInputElement;

    it('hides successful reads of the tools until the switch is on, never a failed or refused one', async () => {
      await create();
      http.expectOne(auditUrl(1)).flush({ items: [check(1, 'Ok'), check(2, 'Unreachable'), check(3, 'Unauthorized'), ENTRY, check(5, 'Ok')], total: 5 });
      await settle(fixture);

      expect(toggle().checked).toBe(false);
      expect(rows()).toHaveLength(3);
      expect(textOf(host.querySelector('#kc-mcp-client-audit-hidden'))).toContain('2');

      toggle().click();
      await settle(fixture);
      expect(rows()).toHaveLength(5);
      expect(host.querySelector('#kc-mcp-client-audit-hidden')).toBeNull();
    });

    it('keeps the pages of all entries, also when a page holds only hidden ones', async () => {
      await create();
      http.expectOne(auditUrl(1)).flush({ items: Array.from({ length: 20 }, (_, index) => check(index, 'Ok')), total: 25 });
      await settle(fixture);

      expect(rows()).toHaveLength(0);
      expect(textOf(host.querySelector('#kc-mcp-client-audit-hidden'))).toContain('20');
      expect(host.querySelector('#kc-mcp-client-audit-empty')).toBeNull();
      expect(button('kc-mcp-client-audit-older').disabled).toBe(false);
    });
  });

  describe('tool names', () => {
    const tools = (knownApp: boolean) => [{ name: 'search_mail', knownApp }];
    const head = (): HTMLElement => host.querySelector('.audit-head') as HTMLElement;

    it('names a tool of a known app in the words of this app and keeps the technical name in the details', async () => {
      await create({ search_mail: 'test.tool.search-mail' });
      http.expectOne(`${CONNECTIONS_URL}/c1/tools`).flush(tools(true));
      http.expectOne(`${CONNECTIONS_URL}/c2/tools`).flush([]);
      http.expectOne(auditUrl(1)).flush({ items: [ENTRY], total: 1 });
      await settle(fixture);

      expect(textOf(head().querySelector('.audit-tool'))).toBe('Search the mail');
      expect(textOf(host.querySelector('.audit-details'))).toContain('search_mail');
    });

    it.each([
      ['another app with a tool of the same name', false, 'c1', 'search_mail'],
      ['a connection that is gone', true, 'gone', 'search_mail'],
      ['a tool named like a property of every object', true, 'c1', 'constructor'],
    ])('keeps the own name in quotation marks for %s', async (_case, knownApp, connectionId, toolName) => {
      await create({ search_mail: 'test.tool.search-mail' });
      http.expectOne(`${CONNECTIONS_URL}/c1/tools`).flush(tools(knownApp));
      http.expectOne(`${CONNECTIONS_URL}/c2/tools`).flush('boom', { status: 500, statusText: 'Server Error' });
      http.expectOne(auditUrl(1)).flush({ items: [{ ...ENTRY, connectionId, toolName }], total: 1 });
      await settle(fixture);

      expect(textOf(head().querySelector('.audit-tool'))).toBe(`“${toolName}”`);
    });
  });

  it('reloads after an error', async () => {
    await create();
    http.expectOne(auditUrl(1)).flush('boom', { status: 500, statusText: 'Server Error' });
    await settle(fixture);
    expect(host.querySelector('#kc-mcp-client-audit-error')).not.toBeNull();

    button('kc-mcp-client-audit-reload').click();
    await settle(fixture);
    http.expectOne(auditUrl(1)).flush({ items: [ENTRY], total: 1 });
    await settle(fixture);
    expect(host.querySelector('#kc-mcp-client-audit-error')).toBeNull();
    expect(rows()).toHaveLength(1);
  });
});
