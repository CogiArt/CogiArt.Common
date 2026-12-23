// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace CogiArt.Common.Api.AppLink;

/// <summary>
/// Opt-in for an AppLink source that keeps its AI providers in the library's tables and uses the library's Auth area: the provider
/// reader and the alarm come from the library. A port the app registered itself stays.
/// </summary>
public static class LibrarySourcePortsServiceCollectionExtensions
{
    public static IServiceCollection AddCogiArtCommonLibrarySourcePorts(this IServiceCollection services)
    {
        services.TryAddScoped<ISharedAiProviderReader, LlmSharedAiProviderReader>();
        services.TryAddScoped<IAppLinkEvents, SignInLogAppLinkEvents>();
        return services;
    }
}
