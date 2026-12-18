// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Card "Tool calls and changes" (kc-mcp-client-audit-card): the audit of the McpClient area, newest first, one page at a time (20 rows,
 * back and forward by the total), as a list that reads in a narrow card: each entry shows the time, the tool (or the kind when there is
 * no tool) and the outcome in its first line; the kind with the policy, the connection, the tool, the duration, the sizes of request and
 * answer and the first characters of the HMACs of arguments and result (never the arguments or the result) sit in a collapsed details
 * part. A call whose outcome is unknown (OutcomeUnknown: it may have been carried out) shows the notice naming the connection below its first
 * line. A filter shows one connection only; changing it starts again at page 1. Readable in a session restricted after a recovery
 * sign-in.
 * @param page - The page shown, counted from 1
 * @param connectionId - The connection the rows are filtered by; null for all
 */
import { MCP_CLIENT_HASHED_TOOL_KEY_PREFIX } from '../shared/mcp-client-routes.constants';
import { ChangeDetectionStrategy, Component, computed, DestroyRef, inject, OnInit, signal } from '@angular/core';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { TranslateModule } from '@ngx-translate/core';
import { KcIconCommandDirective, KcTimestampPipe, LoadedResource } from '../../core';
import { LanguageService } from '../../language';
import { MCP_CLIENT_ICONS } from '../connections/mcp-client-icons.constants';
import { DataMcpClientService } from '../shared/data-mcp-client.service';
import { McpClientAuditEntry } from '../shared/mcp-client-audit-entry.interface';
import { McpClientAuditKind } from '../shared/mcp-client-audit-kind.type';
import { McpClientAuditPage } from '../shared/mcp-client-audit-page.interface';
import { McpClientCallOutcome } from '../shared/mcp-client-call-outcome.type';
import { McpClientConnection } from '../shared/mcp-client-connection.interface';
import { McpClientLimits } from '../shared/mcp-client-limits.constants';
import {
  MCP_CLIENT_AUDIT_KIND_KEYS,
  MCP_CLIENT_CALL_OUTCOME_KEYS,
  MCP_CLIENT_OTHER_AUDIT_KIND_KEY,
  MCP_CLIENT_OUTCOME_UNKNOWN_APP_PARAM,
  MCP_CLIENT_OUTCOME_UNKNOWN_NOTICE_KEY,
  MCP_CLIENT_POLICY_KEYS,
  MCP_CLIENT_STATUS_KEYS,
} from '../shared/mcp-client-text-keys.constants';

const PAGE_SIZE = McpClientLimits.AUDIT_PAGE_SIZE;
const CHECK_KINDS: readonly McpClientAuditKind[] = ['Test', 'RefreshTools'];
const CALL_KINDS: readonly McpClientAuditKind[] = ['Call', 'ConfirmationGiven', 'ConfirmationDeclined'];
const EMPTY_VALUE = '–';
const OUTCOME_UNKNOWN: McpClientCallOutcome = 'OutcomeUnknown';

@Component({
  selector: 'kc-mcp-client-audit-card',
  imports: [TranslateModule, FaIconComponent, KcIconCommandDirective, KcTimestampPipe],
  templateUrl: './kc-mcp-client-audit-card.component.html',
  styleUrl: './kc-mcp-client-audit-card.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class KcMcpClientAuditCardComponent implements OnInit {
  private readonly api = inject(DataMcpClientService);
  private readonly destroyRef = inject(DestroyRef);
  protected readonly page = signal(1);
  protected readonly connectionId = signal<string | null>(null);
  private readonly resource = new LoadedResource<McpClientAuditPage | null>(
    () => this.api.audit(this.page(), PAGE_SIZE, this.connectionId()),
    null,
    this.destroyRef,
  );
  private readonly connectionResource = new LoadedResource<readonly McpClientConnection[]>(() => this.api.connections(), [], this.destroyRef);
  protected readonly audit = this.resource.value;
  protected readonly loading = this.resource.loading;
  protected readonly errorKey = this.resource.errorKey;
  protected readonly connections = this.connectionResource.value;
  protected readonly language = inject(LanguageService).language;
  protected readonly icons = MCP_CLIENT_ICONS;
  protected readonly emptyValue = EMPTY_VALUE;
  protected readonly pages = computed(() => Math.max(1, Math.ceil((this.audit()?.total ?? 0) / PAGE_SIZE)));
  protected readonly hasNext = computed(() => this.page() < this.pages());

  ngOnInit(): void {
    this.connectionResource.load();
    this.resource.load();
  }

  protected reload(): void {
    this.resource.load();
  }

  protected go(step: number): void {
    this.page.update((value) => Math.max(1, value + step));
    this.resource.load();
  }

  protected filter(value: string): void {
    this.connectionId.set(value === '' ? null : value);
    this.page.set(1);
    this.resource.load();
  }

  protected kindKey(entry: McpClientAuditEntry): string {
    return MCP_CLIENT_AUDIT_KIND_KEYS[entry.kind] ?? MCP_CLIENT_OTHER_AUDIT_KIND_KEY;
  }

  protected outcomeKey(entry: McpClientAuditEntry): string | null {
    if (entry.outcome === null) return null;
    if (CHECK_KINDS.includes(entry.kind)) return MCP_CLIENT_STATUS_KEYS[entry.outcome as keyof typeof MCP_CLIENT_STATUS_KEYS] ?? null;
    if (CALL_KINDS.includes(entry.kind)) return MCP_CLIENT_CALL_OUTCOME_KEYS[entry.outcome as keyof typeof MCP_CLIENT_CALL_OUTCOME_KEYS] ?? null;
    return null;
  }

  protected readonly outcomeUnknownKey = MCP_CLIENT_OUTCOME_UNKNOWN_NOTICE_KEY;

  protected outcomeUnknownParams(entry: McpClientAuditEntry): Record<string, string> | null {
    return CALL_KINDS.includes(entry.kind) && entry.outcome === OUTCOME_UNKNOWN ? { [MCP_CLIENT_OUTCOME_UNKNOWN_APP_PARAM]: entry.connectionName } : null;
  }

  protected policyKey(entry: McpClientAuditEntry): string | null {
    return entry.policy === null ? null : (MCP_CLIENT_POLICY_KEYS[entry.policy] ?? null);
  }

  protected toolLabel(toolName: string): string {
    return toolName.startsWith(MCP_CLIENT_HASHED_TOOL_KEY_PREFIX)
      ? MCP_CLIENT_HASHED_TOOL_KEY_PREFIX + this.shortHmac(toolName.slice(MCP_CLIENT_HASHED_TOOL_KEY_PREFIX.length))
      : toolName;
  }

  protected shortHmac(value: string): string {
    return value.slice(0, McpClientLimits.HMAC_SHOWN_LENGTH);
  }
}
