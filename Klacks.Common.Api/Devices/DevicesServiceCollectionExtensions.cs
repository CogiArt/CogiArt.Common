// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Klacks.Common.Api.Devices;

/// <summary>
/// Registers the Devices area when the app switched it on (together with the Auth area).
/// </summary>
internal static class DevicesServiceCollectionExtensions
{
    internal static IServiceCollection AddKlacksCommonDevices<TContext>(this IServiceCollection services)
        where TContext : DbContext => services;
}
