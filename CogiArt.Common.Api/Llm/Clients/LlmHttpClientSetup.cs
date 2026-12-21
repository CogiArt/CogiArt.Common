// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Core.Outbound;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CogiArt.Common.Api.Llm.Clients;

/// <summary>
/// Registers the four named clients of the LLM area. Redirects are never followed (a redirect could carry the key header and the text to
/// another host), no proxy is used, no cookie is kept or sent back (a provider's <c>Set-Cookie</c> never returns on a later request; an
/// app's own primary handler from the customizer must switch cookies off itself), and a connection is reused for at most <see cref="LlmHttpClientLimits.PooledConnectionMinutes"/>
/// minutes. The model client takes no answer larger than <see cref="KcLlmOptions.MaxResponseBytes"/> (2 MB by default): it buffers at
/// most that much, and its <see cref="ResponseSizeCapHandler"/> (the outermost handler) aborts a longer body, also a stream read line by
/// line, with <see cref="LlmProviderErrorTexts.ResponseTooLarge"/>. By default the library refuses no destination (a local Ollama must
/// work). With the opt-in <see cref="KcOutboundAddressGuardOptions"/> (<c>OutboundAddressGuard.Enabled</c>) every one of the four
/// clients gets the connect step of <see cref="KcOutboundAddressGuard"/>, which refuses private and internal addresses that are not on
/// its allow-list; an app primary handler the guard cannot check then stops the start (<see cref="OutboundAddressGuardStartCheck"/>) and
/// fails closed when a client is built, and a primary handler the app swaps in by a later registration is refused when the client is
/// built (<see cref="OutboundAddressGuardHandlerFilter"/>). An app that keeps other rules (approvals, a proxy)
/// puts them into its <see cref="ILlmHttpClientCustomizer"/>, which gives the primary handler and extra handlers of every client. The model
/// update client also carries <see cref="ResponseObservingHandler"/>; the cloud speech client writes no log lines of its own.
/// </summary>
public static class LlmHttpClientSetup
{
    public static IServiceCollection AddCogiArtCommonLlmHttpClients(this IServiceCollection services)
    {
        services.TryAddSingleton<ILlmHttpClientCustomizer, NoLlmHttpClientCustomizer>();
        services.TryAddSingleton(provider =>
            provider.GetService<IOptions<CogiArtCommonOptions>>()?.Value.OutboundAddressGuard ?? new KcOutboundAddressGuardOptions());
        services.TryAddSingleton(provider => new KcOutboundAddressGuard(
            provider.GetRequiredService<KcOutboundAddressGuardOptions>(), provider.GetService<ILoggerFactory>()));
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IHttpMessageHandlerBuilderFilter, OutboundAddressGuardHandlerFilter>());
        services.AddHostedService<OutboundAddressGuardStartCheck>();

        Customized(services.AddHttpClient(
                LlmHttpClientNames.Llm,
                (provider, client) =>
                {
                    client.Timeout = TimeSpan.FromMinutes(LlmHttpClientLimits.LlmTimeoutMinutes);
                    client.MaxResponseContentBufferSize = MaxResponseBytes(provider);
                })
            .AddHttpMessageHandler(provider => new ResponseSizeCapHandler(MaxResponseBytes(provider))));

        Customized(services.AddHttpClient(
                LlmHttpClientNames.Sync,
                client =>
                {
                    client.Timeout = TimeSpan.FromSeconds(LlmHttpClientLimits.SyncTimeoutSeconds);
                    client.MaxResponseContentBufferSize = LlmHttpClientLimits.SyncMaxAnswerBytes;
                })
            .AddHttpMessageHandler(provider => new ResponseObservingHandler(provider.GetRequiredService<ILlmHttpClientCustomizer>())));

        Customized(services.AddHttpClient(
            LlmHttpClientNames.Discovery,
            client =>
            {
                client.Timeout = TimeSpan.FromSeconds(LlmHttpClientLimits.DiscoveryTimeoutSeconds);
                client.MaxResponseContentBufferSize = LlmHttpClientLimits.DiscoveryMaxAnswerBytes;
            }));

        Customized(services.AddHttpClient(LlmHttpClientNames.CloudStt, client => client.Timeout = Timeout.InfiniteTimeSpan)
            .RemoveAllLoggers());
        return services;
    }

    private static int MaxResponseBytes(IServiceProvider provider) =>
        provider.GetService<IOptions<CogiArtCommonOptions>>()?.Value.Llm.MaxResponseBytes ?? KcLlmOptions.DefaultMaxResponseBytes;

    private static void Customized(IHttpClientBuilder builder)
    {
        var name = builder.Name;
        builder
            .ConfigurePrimaryHttpMessageHandler(provider => provider.GetRequiredService<KcOutboundAddressGuard>().Apply(
                name,
                provider.GetRequiredService<ILlmHttpClientCustomizer>().CreatePrimaryHandler(name, provider) ?? DefaultPrimaryHandler()))
            .ConfigureAdditionalHttpMessageHandlers((handlers, provider) =>
            {
                foreach (var handler in provider.GetRequiredService<ILlmHttpClientCustomizer>().CreateHandlers(name, provider))
                {
                    handlers.Add(handler);
                }
            });
    }

    private static SocketsHttpHandler DefaultPrimaryHandler() => new()
    {
        AllowAutoRedirect = false,
        UseProxy = false,
        UseCookies = false,
        PooledConnectionLifetime = TimeSpan.FromMinutes(LlmHttpClientLimits.PooledConnectionMinutes),
    };
}