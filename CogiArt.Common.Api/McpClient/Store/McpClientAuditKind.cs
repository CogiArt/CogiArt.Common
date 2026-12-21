// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.McpClient.Store;

/// <summary>
/// What an audit row of the McpClient area records: a tool call, a test, a tool refresh, or an owner action on a connection, a token or
/// a tool policy, or a confirmation given or declined. Stored as a small integer: never renumber.
/// </summary>
public enum McpClientAuditKind : short
{
    Call = 0,
    Test = 1,
    RefreshTools = 2,
    ConnectionAdded = 3,
    ConnectionChanged = 4,
    TokenReplaced = 5,
    ConnectionDeleted = 6,
    PolicyChanged = 7,
    ConfirmationGiven = 8,
    ConfirmationDeclined = 9,
    EndpointChanged = 10,
}
