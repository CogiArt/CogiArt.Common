// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Common.Api.Mcp.Endpoints;

/// <summary>
/// The body of a token creation: the owner's name for the token and, when the app declares scopes, one of them (null takes the default).
/// </summary>
public sealed class McpTokenInput
{
    public string? Label { get; init; }

    public string? Scope { get; init; }
}
