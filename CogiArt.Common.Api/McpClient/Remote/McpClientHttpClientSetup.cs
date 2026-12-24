// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Hosting;
using CogiArt.Common.Api.Llm.Clients;
using CogiArt.Common.Api.McpClient.Address;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace CogiArt.Common.Api.McpClient.Remote;

/// <summary>
/// Registers the McpClient area's named client: a primary handler that follows no redirect (a redirect could carry a connection's
/// token to another host), uses no proxy, keeps and sends no cookie, reuses a connection for a bounded time and opens every connection
/// through the connect rule of <see cref="McpClientConnectRule"/>; above it <see cref="ResponseSizeCapHandler"/> with
/// <c>McpClient.MaxResponseBytes</c> as the outermost handler, inside it <see cref="McpClientSessionEndHandler"/> (the session-ending
/// DELETE is bounded) and innermost <see cref="McpClientCallSendHandler"/> (whether a tool call's request went out); no timeout of its own (every operation runs under its own deadline) and no
/// log lines of the client (they would name headers). The client has no default headers: each operation's transport carries its own
/// connection's token.
/// </summary>
internal static class McpClientHttpClientSetup
{
    internal const int PooledConnectionMinutes = 2;

    internal static IServiceCollection AddMcpClientHttpClient(this IServiceCollection services)
    {
        services.TryAddSingleton(provider =>
        {
            var options = provider.GetService<IOptions<CogiArtCommonOptions>>()?.Value;
            return new McpClientConnectRule(
                httpsOnThisMachine: options?.McpClient.HttpsHostsOnThisMachine ?? false,
                refusePlainHttp: options?.Hosting.Mode == KcHostingMode.Server);
        });
        services.AddHttpClient(McpClientHttpClientNames.Remote, client => client.Timeout = Timeout.InfiniteTimeSpan)
            .ConfigurePrimaryHttpMessageHandler(provider => PrimaryHandler(provider.GetRequiredService<McpClientConnectRule>().ConnectAsync))
            .AddHttpMessageHandler(provider => new ResponseSizeCapHandler(
                provider.GetService<IOptions<CogiArtCommonOptions>>()?.Value.McpClient.MaxResponseBytes ?? KcMcpClientOptions.DefaultMaxResponseBytes))
            .AddHttpMessageHandler(() => new McpClientSessionEndHandler())
            .AddHttpMessageHandler(() => new McpClientCallSendHandler())
            .RemoveAllLoggers();
        return services;
    }

    /// <param name="connect">The area's connect step (address rule); null connects as the runtime does</param>
    internal static SocketsHttpHandler PrimaryHandler(Func<SocketsHttpConnectionContext, CancellationToken, ValueTask<Stream>>? connect = null) => new()
    {
        AllowAutoRedirect = false,
        UseProxy = false,
        UseCookies = false,
        PooledConnectionLifetime = TimeSpan.FromMinutes(PooledConnectionMinutes),
        ConnectCallback = connect,
    };
}
