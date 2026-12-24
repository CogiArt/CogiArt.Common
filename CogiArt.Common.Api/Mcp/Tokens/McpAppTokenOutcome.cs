// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Mcp.Tokens;

/// <summary>
/// What became of issuing or renewing a token for another app.
/// </summary>
public enum McpAppTokenOutcome
{
    /// <summary>A secret was made; it is in the answer.</summary>
    Done = 0,

    /// <summary>The app declares no such partner.</summary>
    UnknownApp = 1,

    /// <summary>The owner said no or revoked it, or the approved scope or owner changed: only a new yes issues again.</summary>
    ConsentNeeded = 2,

    /// <summary>An active token exists; it can be renewed, not issued again.</summary>
    AlreadyActive = 3,

    /// <summary>The owner has the maximum of active tokens.</summary>
    TooManyTokens = 4,

    /// <summary>No active token to renew: never issued, expired, revoked, or not with the approved scope.</summary>
    NotRenewable = 5,
}
