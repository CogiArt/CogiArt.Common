// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace CogiArt.Common.Api.AppLink.SignIn.Source;

/// <summary>
/// Registers the source side of the sign-in, after <c>AddCogiArtCommon</c> with the AppLink source on. The app's model needs
/// <see cref="Core.CogiArtCommonAreas.SignInSource"/>. An app with its own sessions or its own right registers
/// <see cref="ISignInSourceSessions"/> or <see cref="ISignInLinkRight"/> first.
/// </summary>
public static class SignInSourceServiceCollectionExtensions
{
    public static IServiceCollection AddCogiArtCommonSignInSource<TContext>(this IServiceCollection services)
        where TContext : DbContext
    {
        services.TryAddScoped<ISignInSourceSessions, KcOwnerSignInSessions<TContext>>();
        services.TryAddScoped<ISignInLinkRight, AllowedSectionSignInRight>();
        services.AddScoped<ISignInApprovalRepository, SignInApprovalRepository<TContext>>();
        services.AddSingleton<SignInAnnouncementStore>();
        services.AddSingleton<SignInRefusalPause>();
        services.AddScoped<SignInApprovalIssuer>();
        services.AddScoped<SignInFreshProofService>();
        services.AddScoped<SignInSourceService>();
        services.AddScoped<ISignInRightRepository, SignInRightRepository<TContext>>();
        services.AddScoped<SignInRightService>();
        return services;
    }
}
