// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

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
}
