// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink.Linked;
using CogiArt.Common.Api.AppLink.SignIn.Emergency;
using CogiArt.Common.Api.Auth.Sessions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace CogiArt.Common.Api.AppLink.SignIn.Linked;

/// <summary>
/// Registers the linked side of the sign-in, after <c>AddCogiArtCommon</c> with the Auth area and the linked side of AppLink on. The
/// app's model needs <see cref="Core.CogiArtCommonAreas.SignInLinked"/> next to the Auth area.
/// </summary>
public static class SignInLinkedServiceCollectionExtensions
{
    public static IServiceCollection AddCogiArtCommonSignInLinked<TContext>(this IServiceCollection services)
        where TContext : DbContext
    {
        services.AddSingleton<SignInAttemptStore>();
        services.AddSingleton<SignInUseStore>();
        services.AddSingleton<SignInFloodGate>();
        services.AddScoped<ISignInLinkedRepository, SignInLinkedRepository<TContext>>();
        services.AddScoped<SignInLinkReader>();
        services.AddScoped<SignInSourceClient>();
        services.AddSingleton<SignInAppsCache>();
        services.AddScoped<SignInAppsService>();
        services.AddScoped<ISignInLinkedSessions, LibrarySignInSessions>();
        services.AddScoped<SignInSessionKeeper>();
        services.AddScoped<IOwnerSessionGate>(provider => provider.GetRequiredService<SignInSessionKeeper>());
        services.AddScoped<IHouseSessionCheck>(provider => provider.GetRequiredService<SignInSessionKeeper>());
        services.AddSingleton<EmergencyLinkFile>();
        services.AddScoped<IEmergencyLinkAccountRepository, EmergencyLinkRepository<TContext>>();
        services.AddScoped<IEmergencyLinkRepository>(provider => provider.GetRequiredService<IEmergencyLinkAccountRepository>());
        services.AddScoped<IEmergencyLinkOwner, EmergencyLinkAccountOwner>();
        services.AddScoped<EmergencyLinkCreation>();
        services.AddScoped<IEmergencyLinkSignIn, EmergencyLinkSignIn>();
        services.AddScoped<SignInLinkedService>();
        services.AddHostedService<SignInDeliveryService>();
        return services;
    }

    internal static IServiceCollection AddCogiArtCommonSignInOnly<TContext>(this IServiceCollection services)
        where TContext : DbContext
    {
        services.AddAppLinkHttpClient();
        services.TryAddSingleton<AppLinkSecretProtector>();
        services.AddScoped<IAppLinkLinkedStore, AppLinkLinkedStore<TContext>>();
        services.AddSingleton<SignInAttemptStore>();
        services.AddSingleton<SignInUseStore>();
        services.AddSingleton<SignInFloodGate>();
        services.AddScoped<ISignInLinkedRepository, SignInLinkedRepository<TContext>>();
        services.AddScoped<ISignInOwnSignOutRepository, SignInOwnSignOutRepository<TContext>>();
        services.AddScoped<ISignInLinkedSessions, SignInOnlySessions>();
        services.AddSingleton<EmergencyLinkFile>();
        services.AddScoped<IEmergencyLinkAppRepository, EmergencyLinkAppRepository<TContext>>();
        services.AddScoped<IEmergencyLinkRepository>(provider => provider.GetRequiredService<IEmergencyLinkAppRepository>());
        services.AddScoped<IEmergencyLinkOwner, EmergencyLinkAppOwner>();
        services.AddScoped<EmergencyLinkCreation>();
        services.AddScoped<IEmergencyLinkSignIn, EmergencyLinkAppSignIn>();
        services.AddScoped<SignInLinkReader>();
        services.AddScoped<SignInSourceClient>();
        services.AddSingleton<SignInAppsCache>();
        services.AddScoped<SignInAppsService>();
        services.AddScoped<SignInSessionKeeper>();
        services.AddScoped<SignInLinkedService>();
        services.AddScoped<SignInOnlyLink>();
        services.AddSingleton<SignInHouseContact>();
        services.AddScoped<SignInHouseWatch>();
        services.TryAddSingleton<AppLinkGate>();
        services.TryAddScoped<AppLinkSourceClient>();
        services.TryAddScoped<AppLinkPairingService>();
        services.AddHostedService<SignInDeliveryService>();
        return services;
    }
}
