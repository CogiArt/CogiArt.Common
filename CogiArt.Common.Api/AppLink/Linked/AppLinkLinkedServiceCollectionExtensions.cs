// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace CogiArt.Common.Api.AppLink.Linked;

/// <summary>Registers the linked side of AppLink over the app's context; the LLM area must be on.</summary>
internal static class AppLinkLinkedServiceCollectionExtensions
{
    internal static IServiceCollection AddCogiArtCommonAppLinkLinked<TContext>(this IServiceCollection services)
        where TContext : DbContext
    {
        services.AddAppLinkHttpClient();
        services.TryAddSingleton<AppLinkSecretProtector>();
        services.TryAddSingleton<AppLinkLinkedGate>();
        services.AddScoped<IAppLinkLinkedStore, AppLinkLinkedStore<TContext>>();
        services.AddScoped<IAppLinkUpstreamState, AppLinkLinkedState>();
        services.AddScoped<AppLinkSourceClient>();
        services.AddScoped<AppLinkPlanner>();
        services.AddScoped<AppLinkLinkedService>();
        services.AddHostedService<AppLinkScheduleService>();
        return services;
    }
}
