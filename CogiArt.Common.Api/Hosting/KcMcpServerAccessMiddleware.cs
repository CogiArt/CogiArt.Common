// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using CogiArt.Common.Api.Mcp;
using Microsoft.AspNetCore.Http;

namespace CogiArt.Common.Api.Hosting;

/// <summary>
/// Applies <see cref="McpServerAccess"/> to every path below the MCP route (any letter case, any slashes), before the sign-in: a
/// refused request gets 404.
/// </summary>
/// <param name="next">The next step of the request pipeline</param>
/// <param name="access">Who is admitted</param>
/// <param name="route">The MCP route, e.g. <c>/mcp</c></param>
internal sealed class KcMcpServerAccessMiddleware(RequestDelegate next, McpServerAccess access, string route)
{
    private const char Separator = '/';

    private readonly string[] _route = route.Split(Separator, StringSplitOptions.RemoveEmptyEntries);

    public Task InvokeAsync(HttpContext context)
    {
        if (!IsBelowRoute(context.Request.Path) || (access == McpServerAccess.ThisMachine && IsFromThisMachine(context)))
        {
            return next(context);
        }

        context.Response.StatusCode = StatusCodes.Status404NotFound;
        return Task.CompletedTask;
    }

    private static bool IsFromThisMachine(HttpContext context)
    {
        var client = context.Connection.RemoteIpAddress;
        return context.Features.Get<KcProxySocketConnection>() is not null
            && client is not null
            && IPAddress.IsLoopback(client.IsIPv4MappedToIPv6 ? client.MapToIPv4() : client);
    }

    private bool IsBelowRoute(PathString path)
    {
        var segments = (path.Value ?? string.Empty).Split(Separator, StringSplitOptions.RemoveEmptyEntries);
        return segments.Length >= _route.Length
            && _route.Zip(segments).All(pair => string.Equals(pair.First, pair.Second, StringComparison.OrdinalIgnoreCase));
    }
}
