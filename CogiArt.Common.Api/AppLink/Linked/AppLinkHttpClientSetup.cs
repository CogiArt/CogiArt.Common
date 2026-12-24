// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.Extensions.DependencyInjection.Extensions;
using CogiArt.Common.Api.Core;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.DependencyInjection;

namespace CogiArt.Common.Api.AppLink.Linked;

/// <summary>
/// Registers the one client that talks to the source: no redirects, no proxy, no cookies, no client log lines, a bounded time and a
/// bounded answer. The normal certificate check stays.
/// </summary>
internal static class AppLinkHttpClientSetup
{
    internal static IServiceCollection AddAppLinkHttpClient(this IServiceCollection services)
    {
        services.TryAddSingleton<AppLinkNameResolver>();
        services.TryAddSingleton<AppLinkThisMachineDialer>();
        services.AddHttpClient(AppLinkHttpClientNames.SourceOfThisServer)
            .ConfigurePrimaryHttpMessageHandler(provider => new SocketsHttpHandler
            {
                AllowAutoRedirect = false, UseProxy = false, UseCookies = false,
                ConnectCallback = provider.GetRequiredService<AppLinkThisMachineDialer>().ConnectAsync,
            })
            .RemoveAllLoggers();
        services.AddHttpClient(AppLinkHttpClientNames.Source)
            .ConfigureHttpClient(client =>
            {
                client.Timeout = TimeSpan.FromSeconds(AppLinkLimits.RequestTimeoutSeconds);
                client.MaxResponseContentBufferSize = AppLinkLimits.MaxLinkResponseBytes;
            })
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AllowAutoRedirect = false, UseProxy = false, UseCookies = false })
            .AddHttpMessageHandler(provider => new AppLinkServerHttpsHandler(
                provider.GetRequiredService<IOptions<CogiArtCommonOptions>>(),
                provider.GetRequiredService<IServiceScopeFactory>(),
                provider.GetRequiredService<IHttpMessageHandlerFactory>()))
            .RemoveAllLoggers();
        return services;
    }
}
