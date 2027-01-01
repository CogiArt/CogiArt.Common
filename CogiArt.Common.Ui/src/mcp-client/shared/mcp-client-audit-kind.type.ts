// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export type McpClientAuditKind =
  | 'Call'
  | 'Test'
  | 'RefreshTools'
  | 'ConnectionAdded'
  | 'ConnectionChanged'
  | 'TokenReplaced'
  | 'ConnectionDeleted'
  | 'PolicyChanged'
  | 'ConfirmationGiven'
  | 'ConfirmationDeclined'
  | 'EndpointChanged'
  | 'OutwardSwitchedOff'
  | 'JobPolled'
  | 'TokenRenewed'
  | 'ConnectionSeparated'
  | 'ToolTextKept';
