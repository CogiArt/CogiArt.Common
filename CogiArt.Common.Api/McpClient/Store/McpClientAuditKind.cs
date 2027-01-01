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

    /// <summary>The owner said a connection stays inside: from then on it runs without asking because of foreign content.</summary>
    OutwardSwitchedOff = 11,

    /// <summary>A question about a running job (<see cref="Run.McpClientRun.PollJobAsync"/>).</summary>
    JobPolled = 12,

    /// <summary>A command renewed the secret of a connection the setup made.</summary>
    TokenRenewed = 13,

    /// <summary>A command took the secret of a connection the setup made, after a restore.</summary>
    ConnectionSeparated = 14,

    /// <summary>A tool of a partner app kept its acceptance although its description changed.</summary>
    ToolTextKept = 15,
}
