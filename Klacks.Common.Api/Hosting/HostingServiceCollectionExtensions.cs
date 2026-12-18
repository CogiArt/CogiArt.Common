// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Common.Api.Core;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.HostFiltering;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Klacks.Common.Api.Hosting;

/// <summary>
/// Registers the hosting area. Every mode gets the start check (<see cref="KcHostingStartCheckService"/>, a lifecycle service, so a
/// headless host is checked as well); the local mode adds nothing else. The server mode adds the Unix socket listener
/// (<see cref="KcUnixSocketKestrelSetup"/>), the allowed host (<see cref="KcHostFilteringSetup"/>), the leftover flag of the forwarded headers
/// (<see cref="KcForwardedHeadersState"/>), the socket gate and file-system port (<see cref="KcUnixSocketGate"/>, <see cref="IKcUnixFileSystem"/>,
/// the app's registration before <c>AddKlacksCommon</c> wins) and the steps in front of the app's pipeline (<see cref="KcHostingStartupFilter"/>).
/// </summary>
public static class HostingServiceCollectionExtensions
{
    /// <param name="services">The app's services</param>
    /// <param name="mode">The mode set in the <c>AddKlacksCommon</c> callback</param>
    internal static IServiceCollection AddKlacksCommonHosting(this IServiceCollection services, KcHostingMode mode)
    {
        services.AddSingleton<IHostedService, KcHostingStartCheckService>();
        if (mode != KcHostingMode.Server)
        {
            return services;
        }

        services.AddSingleton<IConfigureOptions<KestrelServerOptions>, KcUnixSocketKestrelSetup>();
        services.AddSingleton<IConfigureOptions<HostFilteringOptions>, KcHostFilteringSetup>();
        services.AddSingleton<KcForwardedHeadersState>();
        services.AddSingleton<KcUnixSocketGate>();
        services.TryAddSingleton<IKcUnixFileSystem, KcUnixFileSystem>();
        services.AddSingleton(provider => KcListeners.From(
            provider.GetRequiredService<IConfiguration>(),
            provider.GetRequiredService<IOptions<KlacksCommonOptions>>().Value.Hosting.UnixSocketPath));
        services.AddTransient<IStartupFilter, KcHostingStartupFilter>();
        return services;
    }
}
