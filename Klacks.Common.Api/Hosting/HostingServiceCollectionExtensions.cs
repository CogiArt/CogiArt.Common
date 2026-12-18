// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Klacks.Common.Api.Hosting;

/// <summary>
/// Registers the hosting area. Every mode gets the start check (<see cref="KcHostingStartCheckService"/>, a lifecycle service, so a
/// headless host is checked as well); the local mode adds nothing else. The server mode adds the Unix socket listener
/// (<see cref="KcUnixSocketKestrelSetup"/>).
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
        return services;
    }
}
