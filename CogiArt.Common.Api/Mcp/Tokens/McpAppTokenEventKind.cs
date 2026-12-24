// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Mcp.Tokens;

/// <summary>What a command did to the token of another app. Stored as a small integer: never renumber.</summary>
public enum McpAppTokenEventKind : short
{
    Issued = 1,
    RenewalOffered = 2,
    Denied = 3,

    /// <summary>Revoked together with all others, after a restore.</summary>
    RevokedWithAll = 4,
}
