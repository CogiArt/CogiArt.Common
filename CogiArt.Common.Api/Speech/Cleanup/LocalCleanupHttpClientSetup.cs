// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.Extensions.DependencyInjection;

namespace CogiArt.Common.Api.Speech.Cleanup;

/// <summary>
/// Registers the named HTTP client of the local cleanup service: no redirects (a redirect could carry the transcript to another host),
/// no proxy, no cookies, no timeout of its own (every call is limited by its caller), and none of the client's own log lines. It has no key handler:
/// the cleanup service needs no key, and the key of the speech service never goes to it. Private, LAN and loopback
/// addresses are not blocked: the library calls the address the app configured.
/// </summary>
internal static class LocalCleanupHttpClientSetup
{
    internal static IServiceCollection AddLocalCleanupHttpClient(this IServiceCollection services)
    {
        services.AddHttpClient(LocalCleanupContract.HttpClientName, client => client.Timeout = Timeout.InfiniteTimeSpan)
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AllowAutoRedirect = false, UseProxy = false, UseCookies = false })
            .RemoveAllLoggers();
        return services;
    }
}
