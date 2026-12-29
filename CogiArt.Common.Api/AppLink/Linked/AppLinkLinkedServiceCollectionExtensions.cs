// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink.SameMachine;
using CogiArt.Common.Api.Llm.Providers;
using CogiArt.Common.Api.AppLink.Sections;
using CogiArt.Common.Api.Retention;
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
        services.TryAddSingleton(_ => AppLinkSameMachineFolder.OfTheUser());
        services.AddAppLinkHttpClient();
        services.TryAddSingleton<AppLinkSecretProtector>();
        services.TryAddSingleton<AppLinkGate>();
        services.AddScoped<IAppLinkLinkedStore, AppLinkLinkedStore<TContext>>();
        services.AddSingleton<AppLinkRefreshBrake>();
        services.AddSingleton<AppLinkProfileCache>();
        services.AddScoped<IAppLinkUpstreamState, AppLinkLinkedState>();
        services.AddScoped<AppLinkSourceClient>();
        services.AddScoped<AppLinkPlanner>();
        services.AddScoped<AppLinkSharedAdopter>();
        services.AddScoped<AppLinkLinkedService>();
        services.TryAddScoped<AppLinkPairingService>();
        services.AddScoped<IAppLinkSharedSectionStore, AppLinkSharedSectionStore<TContext>>();
        services.AddScoped<IAppLinkSharedContent, AppLinkSharedSectionStore<TContext>>();
        services.AddScoped<AppLinkSharedSectionSync>();
        services.AddScoped<IKeptConversationRetention, SharedSectionKeptConversationRetention>();
        services.AddScoped<IConversationRetentionOrigin, LinkedConversationRetentionOrigin>();
        services.AddScoped<LlmProviderRest>();
        services.AddScoped<ILlmProviderRest>(provider => provider.GetRequiredService<LlmProviderRest>());
        services.TryAddEnumerable(ServiceDescriptor.Scoped<IAppLinkSectionConsumer, ProfileSectionConsumer>());
        services.AddHostedService<AppLinkScheduleService>();
        return services;
    }
}
