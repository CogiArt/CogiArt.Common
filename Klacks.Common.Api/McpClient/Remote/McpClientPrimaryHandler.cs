// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Common.Api.McpClient.Remote;

/// <summary>
/// The primary handler of the McpClient area's named client: it follows no redirect (a redirect could carry a connection's token to
/// another host), uses no proxy, keeps and sends no cookie (a server's <c>Set-Cookie</c> never comes back on a later request), reuses a
/// connection for a bounded time, and lets the area check every address before a connection is opened.
/// </summary>
internal static class McpClientPrimaryHandler
{
    internal const int PooledConnectionMinutes = 2;

    /// <param name="connect">The area's connect step (address rule); null connects as the runtime does</param>
    internal static SocketsHttpHandler Create(Func<SocketsHttpConnectionContext, CancellationToken, ValueTask<Stream>>? connect = null) => new()
    {
        AllowAutoRedirect = false,
        UseProxy = false,
        UseCookies = false,
        PooledConnectionLifetime = TimeSpan.FromMinutes(PooledConnectionMinutes),
        ConnectCallback = connect,
    };
}
