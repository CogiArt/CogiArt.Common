// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Common.Api.Preferences;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Klacks.Common.Api.Core;

/// <summary>
/// Registers the library's services over the app's own database context. The ports (<see cref="ICurrentOwnerId"/>,
/// <see cref="IUiLanguageChangedHook"/>, <see cref="TimeProvider"/>) get defaults only when the app registered none, so an app may
/// register its own before this call.
/// </summary>
public static class KlacksCommonServiceCollectionExtensions
{
    public static IServiceCollection AddKlacksCommon<TContext>(this IServiceCollection services, Action<KlacksCommonOptions>? configure = null)
        where TContext : DbContext
    {
        var options = services.AddOptions<KlacksCommonOptions>();
        if (configure is not null)
        {
            options.Configure(configure);
        }

        services.TryAddSingleton(TimeProvider.System);
        services.TryAddScoped<ICurrentOwnerId, SingleOwnerId>();
        services.TryAddScoped<IUiLanguageChangedHook, NoUiLanguageChangedHook>();
        services.AddScoped<IOwnerPreferenceRepository, OwnerPreferenceRepository<TContext>>();
        services.AddScoped<OwnerPreferenceService>();
        return services;
    }
}
