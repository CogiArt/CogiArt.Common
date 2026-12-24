// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.McpClient;
using CogiArt.Common.Api.McpClient.Run;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace CogiArt.Common.Demo.Api.DemoMcpClient;

/// <summary>
/// The demo's stand-in for an app's chat route over <see cref="IKcMcpClientService"/> (the library has no route that runs a tool):
/// the catalogue, one tool call (a new run or a given one) and the owner's answer to a waiting call. Owner cookie only; the demo
/// request header on the two writes, as on every demo write; the recovery gate on the writes, the catalogue readable.
/// </summary>
public static class DemoMcpClientRoutes
{
    public const string Catalog = "api/demo/mcp-client/catalog";
    public const string Call = "api/demo/mcp-client/call";
    public const string Confirm = "api/demo/mcp-client/confirm";

    /// <param name="endpoints">The demo's route builder</param>
    public static IEndpointRouteBuilder MapDemoMcpClient(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup(string.Empty).RequireScheme(KcAuthOptions.DefaultSchemeName).RequireUnrestrictedOwnerSession();
        group.MapGet(Catalog, (IKcMcpClientService mcp, CancellationToken cancellationToken) =>
            mcp.GetCatalogAsync(McpClientCatalogMode.Refresh, cancellationToken)).AllowRecoveryRestrictedSession();
        group.MapPost(Call, CallAsync).AddEndpointFilter<DemoRequestHeaderFilter>();
        group.MapPost(Confirm, ConfirmAsync).AddEndpointFilter<DemoRequestHeaderFilter>();
        return endpoints;
    }

    private static async Task<IResult> CallAsync(DemoMcpClientCallInput input, IKcMcpClientService mcp, CancellationToken cancellationToken)
    {
        var run = input.RunId is { } id ? mcp.FindRun(id) : mcp.BeginRun(false);
        if (run is null)
        {
            return Results.NotFound();
        }

        return Results.Ok(new DemoMcpClientAnswer(run.Id, await run.CallToolAsync(input.ToolKey, input.Arguments, cancellationToken)));
    }

    private static async Task<IResult> ConfirmAsync(DemoMcpClientConfirmInput input, IKcMcpClientService mcp, CancellationToken cancellationToken)
    {
        if (mcp.FindRun(input.RunId) is not { } run)
        {
            return Results.NotFound();
        }

        if (!input.Confirm)
        {
            await run.DeclineAsync(input.PendingId, cancellationToken);
            return Results.NoContent();
        }

        return Results.Ok(new DemoMcpClientAnswer(run.Id, await run.ConfirmAsync(input.PendingId, cancellationToken)));
    }
}
