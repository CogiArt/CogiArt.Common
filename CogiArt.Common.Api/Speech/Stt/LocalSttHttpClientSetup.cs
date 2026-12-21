// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.Extensions.DependencyInjection;

namespace CogiArt.Common.Api.Speech.Stt;

/// <summary>
/// Registers the named HTTP client of the local speech service. Redirects are never followed (a redirect could carry the access key
/// and the audio to another host), no proxy is used and no cookie is kept or sent back; the client has no timeout of its own, because every call is limited by its own time source (60
/// seconds to transcribe, 5 to check health or list the models, up to 45 to install a model); the client's own log lines are removed, because they would name the
/// headers of the request (its length among them). Private, LAN and loopback addresses are NOT blocked: the library calls the address
/// the app configured. A configured key of the service is added by <see cref="LocalSttApiKeyHandler"/>.
/// </summary>
internal static class LocalSttHttpClientSetup
{
    internal static IServiceCollection AddLocalSttHttpClient(this IServiceCollection services)
    {
        services.AddTransient<LocalSttApiKeyHandler>();
        services.AddHttpClient(LocalSttContract.HttpClientName, client => client.Timeout = Timeout.InfiniteTimeSpan)
            .AddHttpMessageHandler<LocalSttApiKeyHandler>()
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AllowAutoRedirect = false, UseProxy = false, UseCookies = false })
            .RemoveAllLoggers();
        return services;
    }
}
