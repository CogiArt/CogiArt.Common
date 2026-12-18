// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Common.Api.Devices.Pairing;
using Klacks.Common.Api.Devices.Service;
using Klacks.Common.Api.Devices.Store;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Klacks.Common.Api.Devices;

/// <summary>
/// Registers the Devices area when the app switched it on (together with the Auth area): the device store over the app's context, the
/// in-memory pairing codes (one per process), the owner and pairing services and the sweep.
/// </summary>
internal static class DevicesServiceCollectionExtensions
{
    internal static IServiceCollection AddKlacksCommonDevices<TContext>(this IServiceCollection services)
        where TContext : DbContext
    {
        services.TryAddScoped<IPairedDeviceRepository, PairedDeviceRepository<TContext>>();
        services.TryAddSingleton<PendingPairingCodeStore>();
        services.TryAddScoped<DeviceService>();
        services.TryAddScoped<DevicePairingService>();
        services.AddHostedService<DevicesSweepService>();
        return services;
    }
}
