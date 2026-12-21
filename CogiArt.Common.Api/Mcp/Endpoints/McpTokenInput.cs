// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Mcp.Endpoints;

/// <summary>
/// The body of a token creation: the owner's name for the token and, when the app declares scopes, one of them (null takes the default);
/// <see cref="Confirmed"/> is the owner's explicit confirmation a scope of <c>KcMcpOptions.ConfirmScopes</c> needs.
/// </summary>
public sealed class McpTokenInput
{
    public string? Label { get; init; }

    public string? Scope { get; init; }

    public bool? Confirmed { get; init; }
}
