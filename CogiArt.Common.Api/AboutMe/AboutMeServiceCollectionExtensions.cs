// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Llm.Masking;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace CogiArt.Common.Api.AboutMe;

/// <summary>Registers a linked app's reader of the details, with the kinds the app asks for.</summary>
public static class AboutMeServiceCollectionExtensions
{
    public static IServiceCollection AddCogiArtCommonAboutMeReader(this IServiceCollection services, params AboutMeKind[] kinds)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton(new AboutMeWanted(kinds.Distinct().ToList()));
        services.TryAddSingleton<AboutMeMemory>();
        services.AddScoped<IAboutMeReader, LinkedAboutMeReader>();
        return services;
    }

    /// <summary>
    /// The masking also replaces what the house hands this app for that purpose only. The values stay in the masking; the app names no
    /// kind and never sees one.
    /// </summary>
    public static IServiceCollection AddCogiArtCommonHouseMaskValues(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<IHouseMaskValues, HouseMaskValues>();
        return services;
    }
}
