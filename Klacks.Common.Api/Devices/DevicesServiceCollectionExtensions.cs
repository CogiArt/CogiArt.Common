// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Common.Api.Devices.Auth;
using Klacks.Common.Api.Devices.Pairing;
using Klacks.Common.Api.Devices.Service;
using Klacks.Common.Api.Devices.Store;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace Klacks.Common.Api.Devices;

/// <summary>
/// Registers the Devices area when the app switched it on (together with the Auth area): the device store over the app's context, the
/// in-memory pairing codes (one per process), the audit key and the address value of the audit, the owner and pairing services, the sweep, the start warning about a key ring the app did not persist, the device token scheme with its brake (its handler logs nothing below Warning).
/// </summary>
internal static class DevicesServiceCollectionExtensions
{
    internal static IServiceCollection AddKlacksCommonDevices<TContext>(this IServiceCollection services)
        where TContext : DbContext
    {
        services.TryAddScoped<IPairedDeviceRepository, PairedDeviceRepository<TContext>>();
        services.TryAddSingleton<PendingPairingCodeStore>();
        services.TryAddSingleton<IPairingCodeRevoker>(provider => provider.GetRequiredService<PendingPairingCodeStore>());
        services.TryAddScoped<IDeviceAuditKeyRepository, DeviceAuditKeyRepository<TContext>>();
        services.TryAddSingleton<DeviceAuditKeyCache>();
        services.TryAddScoped<DeviceAddressPseudonym>();
        services.TryAddScoped<DeviceService>();
        services.TryAddScoped<DevicePairingService>();
        services.AddHostedService<DevicesSweepService>();
        services.AddHostedService<DevicesKeyRingStartWarning>();
        services.TryAddSingleton<DevicesFailureBrake>();
        services.AddLogging(logging => logging.AddFilter(typeof(DeviceTokenAuthenticationHandler).FullName, LogLevel.Warning));
        services.AddAuthentication()
            .AddScheme<DeviceTokenSchemeOptions, DeviceTokenAuthenticationHandler>(KcDevicesAuthentication.SchemeName, configureOptions: null);
        return services;
    }
}
