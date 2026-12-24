// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink.SameMachine;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace CogiArt.Common.Api.AppLink.Source;

/// <summary>
/// Registers the source side of AppLink. It needs neither the Auth nor the LLM area: the app's providers come through
/// <see cref="ISharedAiProviderReader"/>, the alarm through <see cref="IAppLinkEvents"/>, and the owner routes are pinned to the app's own scheme.
/// </summary>
internal static class AppLinkSourceServiceCollectionExtensions
{
    internal static IServiceCollection AddCogiArtCommonAppLinkSource<TContext>(this IServiceCollection services)
        where TContext : DbContext
    {
        services.TryAddSingleton(_ => AppLinkSameMachineFolder.OfTheUser());
        services.TryAddScoped<IAppLinkUpstreamState, NoAppLinkUpstream>();
        services.TryAddSingleton<AppLinkSecretProtector>();
        services.AddScoped<IAppLinkClientRepository, AppLinkClientRepository<TContext>>();
        services.AddScoped<AppLinkSourceService>();
        services.AddSingleton<AppLinkFailureBrake>();
        services.AddSingleton<AppLinkExchangeBrake>();
        services.TryAddSingleton<AppLinkGate>();
        services.AddLogging(logging => logging.AddFilter(typeof(AppLinkTokenAuthenticationHandler).FullName, LogLevel.Warning));
        services.AddAuthentication()
            .AddScheme<AppLinkTokenSchemeOptions, AppLinkTokenAuthenticationHandler>(
                KcAppLinkAuthentication.SchemeName, configureOptions: null);
        services.AddAuthorizationCore(authorization => authorization.AddPolicy(
            KcAppLinkAuthentication.PolicyName,
            new AuthorizationPolicyBuilder(KcAppLinkAuthentication.SchemeName).RequireAuthenticatedUser().Build()));
        return services;
    }
}
