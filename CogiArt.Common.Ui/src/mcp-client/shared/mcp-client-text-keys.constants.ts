// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The i18n keys the McpClient cards show for the names the API sends: connection status, tool state, policy, hint, why a tool is
 * unusable, audit kind and call outcome, each with an "other" text for a name the library does not know. Keys are written out in full
 * so the catalogue guard sees them.
 */
import { McpClientAuditKind } from './mcp-client-audit-kind.type';
import { McpClientCallOutcome } from './mcp-client-call-outcome.type';
import { McpClientConnectionStatus } from './mcp-client-connection-status.type';
import { McpClientToolHints } from './mcp-client-tool-hints.interface';
import { McpClientToolPolicy } from './mcp-client-tool-policy.type';
import { McpClientToolState } from './mcp-client-tool-state.type';
import { McpClientUnusableReason } from './mcp-client-unusable-reason.type';

export const MCP_CLIENT_STATUS_KEYS: Readonly<Record<McpClientConnectionStatus, string>> = {
  NeverChecked: 'mcp-client.status.never-checked',
  Ok: 'mcp-client.status.ok',
  Unauthorized: 'mcp-client.status.unauthorized',
  Unreachable: 'mcp-client.status.unreachable',
  AddressRefused: 'mcp-client.status.address-refused',
  Redirected: 'mcp-client.status.redirected',
  Timeout: 'mcp-client.status.timeout',
  TooLarge: 'mcp-client.status.too-large',
  ProtocolError: 'mcp-client.status.protocol-error',
  TooManyTools: 'mcp-client.status.too-many-tools',
  ServerError: 'mcp-client.status.server-error',
  TokenUnreadable: 'mcp-client.status.token-unreadable',
};
export const MCP_CLIENT_OTHER_STATUS_KEY = 'mcp-client.status.other';

export const MCP_CLIENT_TOOL_STATE_KEYS: Readonly<Record<McpClientToolState, string>> = {
  New: 'mcp-client.tools.state.new',
  Accepted: 'mcp-client.tools.state.accepted',
  Changed: 'mcp-client.tools.state.changed',
  Gone: 'mcp-client.tools.state.gone',
  Unusable: 'mcp-client.tools.state.unusable',
};

export const MCP_CLIENT_POLICY_KEYS: Readonly<Record<McpClientToolPolicy, string>> = {
  Off: 'mcp-client.policy.off',
  Confirm: 'mcp-client.policy.confirm',
  Allowed: 'mcp-client.policy.allowed',
};

export const MCP_CLIENT_HINT_KEYS: Readonly<Record<keyof McpClientToolHints, string>> = {
  readOnly: 'mcp-client.tools.hint.read-only',
  destructive: 'mcp-client.tools.hint.destructive',
  idempotent: 'mcp-client.tools.hint.idempotent',
  openWorld: 'mcp-client.tools.hint.open-world',
};

export const MCP_CLIENT_UNUSABLE_KEYS: Readonly<Record<McpClientUnusableReason, string>> = {
  NameNotUsable: 'mcp-client.tools.unusable.name',
  DescriptionTooLong: 'mcp-client.tools.unusable.description',
  SchemaTooLarge: 'mcp-client.tools.unusable.schema',
  ServerUnnamed: 'mcp-client.tools.unusable.server-unnamed',
  SchemaInvalid: 'mcp-client.tools.unusable.schema-invalid',
};
export const MCP_CLIENT_OTHER_UNUSABLE_KEY = 'mcp-client.tools.unusable.other';

export const MCP_CLIENT_AUDIT_KIND_KEYS: Readonly<Record<McpClientAuditKind, string>> = {
  Call: 'mcp-client.audit.kind.call',
  Test: 'mcp-client.audit.kind.test',
  RefreshTools: 'mcp-client.audit.kind.refresh-tools',
  ConnectionAdded: 'mcp-client.audit.kind.connection-added',
  ConnectionChanged: 'mcp-client.audit.kind.connection-changed',
  TokenReplaced: 'mcp-client.audit.kind.token-replaced',
  ConnectionDeleted: 'mcp-client.audit.kind.connection-deleted',
  PolicyChanged: 'mcp-client.audit.kind.policy-changed',
  ConfirmationGiven: 'mcp-client.audit.kind.confirmation-given',
  ConfirmationDeclined: 'mcp-client.audit.kind.confirmation-declined',
  EndpointChanged: 'mcp-client.audit.kind.endpoint-changed',
  OutwardSwitchedOff: 'mcp-client.audit.kind.outward-switched-off',
  JobPolled: 'mcp-client.audit.kind.job-polled',
  TokenRenewed: 'mcp-client.audit.kind.token-renewed',
  ConnectionSeparated: 'mcp-client.audit.kind.connection-separated',
  ToolTextKept: 'mcp-client.audit.kind.tool-text-kept',
};
export const MCP_CLIENT_OTHER_AUDIT_KIND_KEY = 'mcp-client.audit.kind.other';

export const MCP_CLIENT_CALL_OUTCOME_KEYS: Readonly<Record<McpClientCallOutcome, string>> = {
  Ok: 'mcp-client.audit.outcome.ok',
  ToolError: 'mcp-client.audit.outcome.tool-error',
  RequiresConfirmation: 'mcp-client.audit.outcome.requires-confirmation',
  ToolUnknown: 'mcp-client.audit.outcome.tool-unknown',
  ToolOff: 'mcp-client.audit.outcome.tool-off',
  ToolChanged: 'mcp-client.audit.outcome.tool-changed',
  ConnectionDisabled: 'mcp-client.audit.outcome.connection-disabled',
  CallBudgetExceeded: 'mcp-client.audit.outcome.call-budget-exceeded',
  Busy: 'mcp-client.audit.outcome.busy',
  RepeatedWriteRefused: 'mcp-client.audit.outcome.repeated-write-refused',
  ArgumentsTooLarge: 'mcp-client.audit.outcome.arguments-too-large',
  ArgumentsInvalid: 'mcp-client.audit.outcome.arguments-invalid',
  SecretInArguments: 'mcp-client.audit.outcome.secret-in-arguments',
  PendingNotFound: 'mcp-client.audit.outcome.pending-not-found',
  Unauthorized: 'mcp-client.audit.outcome.unauthorized',
  Unreachable: 'mcp-client.audit.outcome.unreachable',
  AddressRefused: 'mcp-client.audit.outcome.address-refused',
  Redirected: 'mcp-client.audit.outcome.redirected',
  Timeout: 'mcp-client.audit.outcome.timeout',
  ResponseTooLarge: 'mcp-client.audit.outcome.response-too-large',
  ProtocolError: 'mcp-client.audit.outcome.protocol-error',
  ServerError: 'mcp-client.audit.outcome.server-error',
  Declined: 'mcp-client.audit.outcome.declined',
  TokenUnreadable: 'mcp-client.audit.outcome.token-unreadable',
  ServerChanged: 'mcp-client.audit.outcome.server-changed',
  TooManyPendingCalls: 'mcp-client.audit.outcome.too-many-pending-calls',
  OutcomeUnknown: 'mcp-client.audit.outcome.outcome-unknown',
  PollNotAllowed: 'mcp-client.audit.outcome.poll-not-allowed',
  NoRunningJob: 'mcp-client.audit.outcome.no-running-job',
};

/**
 * The owner-facing notice of an OutcomeUnknown call (a writing call that may have been carried out; never repeat it blindly), with the
 * connection's name as its only parameter: translate(MCP_CLIENT_OUTCOME_UNKNOWN_NOTICE_KEY, { [MCP_CLIENT_OUTCOME_UNKNOWN_APP_PARAM]: name }).
 * The API's result carries the same meaning for the model (McpClientOutcomeUnknownTexts).
 */
export const MCP_CLIENT_OUTCOME_UNKNOWN_NOTICE_KEY = 'mcp-client.call.outcome-unknown';
export const MCP_CLIENT_OUTCOME_UNKNOWN_APP_PARAM = 'app';
