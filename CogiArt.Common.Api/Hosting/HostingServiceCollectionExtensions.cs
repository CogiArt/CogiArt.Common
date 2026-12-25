// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.HostFiltering;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace CogiArt.Common.Api.Hosting;

/// <summary>
/// Registers the hosting area. Every mode gets the start check (<see cref="KcHostingStartCheckService"/>, a lifecycle service, so a
/// headless host is checked as well), the allowed hosts (<see cref="KcHostFilteringSetup"/>), the listeners and the steps in front of the
/// app's pipeline (<see cref="KcHostingStartupFilter"/>: in the local mode the host filter and the Origin rule). The server mode adds the
/// Unix socket listener (<see cref="KcUnixSocketKestrelSetup"/>), the leftover flag of the forwarded headers
/// (<see cref="KcForwardedHeadersState"/>), the socket gate and file-system port (<see cref="KcUnixSocketGate"/>, <see cref="IKcUnixFileSystem"/>,
/// the app's registration before <c>AddCogiArtCommon</c> wins).
/// </summary>
public static class HostingServiceCollectionExtensions
{
    /// <summary>The writer of the instance secret; it writes only when <c>MapCogiArtCommonInstanceProof</c> gave it one.</summary>
    internal static IServiceCollection AddCogiArtCommonInstanceSecret(this IServiceCollection services)
    {
        services.AddSingleton<KcInstanceSecretPublisher>();
        services.AddSingleton<IHostedService>(provider => provider.GetRequiredService<KcInstanceSecretPublisher>());
        return services;
    }

    /// <param name="services">The app's services</param>
    /// <param name="mode">The mode set in the <c>AddCogiArtCommon</c> callback</param>
    internal static IServiceCollection AddCogiArtCommonHosting(this IServiceCollection services, KcHostingMode mode)
    {
        services.AddSingleton<IHostedService, KcHostingStartCheckService>();
        services.AddCogiArtCommonInstanceSecret();
        services.AddSingleton<IConfigureOptions<HostFilteringOptions>, KcHostFilteringSetup>();
        services.AddSingleton(provider => KcListeners.From(
            provider.GetRequiredService<IConfiguration>(),
            provider.GetRequiredService<IOptions<CogiArtCommonOptions>>().Value.Hosting is { IsServer: true } hosting ? hosting.UnixSocketPath : null));
        services.AddTransient<IStartupFilter, KcHostingStartupFilter>();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<MatcherPolicy, KcWriteKindPolicy>());
        if (mode != KcHostingMode.Server)
        {
            return services;
        }

        services.AddSingleton<IConfigureOptions<KestrelServerOptions>, KcUnixSocketKestrelSetup>();
        services.AddSingleton<KcForwardedHeadersState>();
        services.AddSingleton<KcUnixSocketGate>();
        services.TryAddSingleton<IKcUnixFileSystem, KcUnixFileSystem>();
        return services;
    }
}
