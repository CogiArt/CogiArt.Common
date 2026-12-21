// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Nodes;
using CogiArt.Common.Api.Mcp.Auth;
using Microsoft.AspNetCore.Http;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace CogiArt.Common.Api.Mcp;

/// <summary>
/// Tells a connecting client the scopes of the token it signed in with, as the non-standard server capability
/// <see cref="Key"/> = <c>{"scopes": [...]}</c> (a list, today with 0 or 1 entry). It is set per request on the session's own options, so
/// it reaches the client in the answer to <c>initialize</c> and to <c>server/discover</c>. Information only: the server decides what a
/// token may do, the client never does.
/// </summary>
public static class McpTokenScopeCapability
{
    public const string Key = "cogiart-common/token-scope";
    public const string ScopesProperty = "scopes";

    /// <param name="http">The request; its principal is the signed-in MCP token</param>
    /// <param name="options">The options of this request's session, never the shared ones</param>
    internal static Task ApplyAsync(HttpContext http, McpServerOptions options, CancellationToken cancellationToken)
    {
        if (McpCallerReader.Read(http.User) is not { } caller)
        {
            return Task.CompletedTask;
        }

        var current = options.Capabilities;
        var experimental = current?.Experimental is { } existing
            ? new Dictionary<string, object>(existing, StringComparer.Ordinal)
            : new Dictionary<string, object>(StringComparer.Ordinal);
        var scopes = new JsonArray();
        if (caller.Scope is not null)
        {
            scopes.Add(caller.Scope);
        }

        experimental[Key] = new JsonObject { [ScopesProperty] = scopes };
        options.Capabilities = new ServerCapabilities
        {
            Completions = current?.Completions,
            Experimental = experimental,
            Extensions = current?.Extensions,
            Logging = current?.Logging,
            Prompts = current?.Prompts,
            Resources = current?.Resources,
            Tools = current?.Tools,
        };
        return Task.CompletedTask;
    }
}
