// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.LocalApps;
using CogiArt.Common.Api.Auth.OwnProof;
using CogiArt.Common.Api.Auth.Passkeys;
using CogiArt.Common.Api.Auth.Accounts;
using CogiArt.Common.Api.Auth.Maintenance;
using CogiArt.Common.Api.Auth.SecondFactor;
using CogiArt.Common.Api.Auth.Sessions;
using CogiArt.Common.Api.Auth.Setup;
using CogiArt.Common.Api.Auth.SignInLog;
using CogiArt.Common.Api.Auth.Throttle;
using CogiArt.Common.Api.Auth.Web;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Hosting;
using CogiArt.Common.Api.Auth.Mcp;
using CogiArt.Common.Api.Mcp.Tokens;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace CogiArt.Common.Api.Auth;

/// <summary>
/// Registers the Auth area (only when <see cref="KcAuthOptions.Enabled"/> is set in the <c>AddCogiArtCommon</c> callback): the cookie
/// scheme <see cref="KcAuthOptions.SchemeName"/> (the cookie named and flagged by <see cref="KcHostingCookies"/> for the hosting mode, a
/// persistent cookie for the absolute session time, status codes instead of redirects, every request checked against the session rows),
/// the repositories over the app's context, the hasher (the app may register its own <see cref="IOwnerPasswordHasher"/> first), the setup
/// code gate with its start step, the sweep, the owner reset and the flood limit. With the MCP area on, the library's always-active MCP owner
/// gate is replaced by <see cref="AuthMcpOwnerGate{TContext}"/> (a gate the app registered stays). The library sets no default scheme, no fallback policy and no rate limiter of the
/// app. The session cookie joins <see cref="KcHostingOptions.OriginRuleCookieNames"/> when the app declared that list; an empty list stays
/// empty, so every cookie keeps counting (fail closed).
/// </summary>
internal static class AuthServiceCollectionExtensions
{
    /// <param name="services">The app's services</param>
    /// <param name="schemeName">The cookie scheme name from the registration callback</param>
    internal static IServiceCollection AddCogiArtCommonAuth<TContext>(this IServiceCollection services, string schemeName)
        where TContext : DbContext
    {
        services.PostConfigure<CogiArtCommonOptions>(AddSessionCookieToOriginRule);
        services.TryAddSingleton<IOwnerPasswordHasher, AspNetOwnerPasswordHasher>();
        services.AddSingleton<SetupLinkFile>();
        services.AddSingleton<ISetupCodeGate, SetupCodeGate>();
        services.TryAddScoped<ILocalAppOwner, LocalAppAccountOwner>();
        services.AddSingleton<KcAuthFloodGate>();
        services.AddHostedService<OwnerEndpointCheckService>();
        services.AddHostedService<SetupCodeStartupService>();
        services.AddHostedService<AuthSweepService>();
        services.AddScoped<IOwnerReset, OwnerReset<TContext>>();
        services.AddScoped<IOwnerAccountRepository, OwnerAccountRepository<TContext>>();
        services.AddScoped<IOwnerSessionRepository, OwnerSessionRepository<TContext>>();
        services.AddScoped<IOwnerSessionWrite, OwnerSessionWrite<TContext>>();
        services.AddScoped<ISignInEventRepository, SignInEventRepository<TContext>>();
        services.AddScoped<IAuthThrottleRepository, AuthThrottleRepository<TContext>>();
        services.AddScoped<OwnerSessionIssuer>();
        services.AddScoped<OwnerSessionValidator>();
        services.AddScoped<SignInEventRecorder>();
        services.AddScoped<OwnerCookieEvents>();
        services.AddSingleton<IPendingTotpEnrolmentStore, InMemoryPendingTotpEnrolmentStore>();
        services.AddSingleton<IOwnerTotpSecretProtector, DataProtectionOwnerTotpSecretProtector>();
        services.AddScoped<IOwnerSecondFactorRepository, OwnerSecondFactorRepository<TContext>>();
        services.AddScoped<OwnerSecondFactor>();
        services.AddScoped<StepUpCodeCheck>();
        services.AddSingleton<OwnProofFloodGate>();
        services.AddScoped<OwnProofGate>();
        services.AddScoped<IOwnerPasskeyRepository, OwnerPasskeyRepository<TContext>>();
        services.AddSingleton<PasskeyChallengeStore>();
        services.AddSingleton<PasskeyRelyingParty>();
        services.AddSingleton<PasskeyFloodGate>();
        services.AddScoped<PasskeyProofCheck>();
        services.AddAuthentication().AddCookie(schemeName);
        services.AddOptions<CookieAuthenticationOptions>(schemeName).Configure<IOptions<CogiArtCommonOptions>>(ConfigureCookie);
        ReplaceDefaultMcpOwnerGate<TContext>(services);
        return services;
    }

    private static void ReplaceDefaultMcpOwnerGate<TContext>(IServiceCollection services)
        where TContext : DbContext
    {
        var active = services.LastOrDefault(descriptor => !descriptor.IsKeyedService && descriptor.ServiceType == typeof(IMcpOwnerGate));
        if (active?.ImplementationType == typeof(AlwaysActiveMcpOwnerGate))
        {
            services.Remove(active);
            services.AddScoped<IMcpOwnerGate, AuthMcpOwnerGate<TContext>>();
        }
    }

    private static void ConfigureCookie(CookieAuthenticationOptions cookie, IOptions<CogiArtCommonOptions> options)
    {
        var common = options.Value;
        KcHostingCookies.Apply(cookie.Cookie, common.Auth.CookieName, common.Hosting.Mode);
        cookie.ExpireTimeSpan = TimeSpan.FromDays(OwnerSessionDefaults.AbsoluteDays);
        cookie.SlidingExpiration = false;
        cookie.EventsType = typeof(OwnerCookieEvents);
    }

    private static void AddSessionCookieToOriginRule(CogiArtCommonOptions options)
    {
        var names = options.Hosting.OriginRuleCookieNames ?? [];
        if (!options.Auth.Enabled || names.Count == 0 || names.Contains(options.Auth.CookieName, StringComparer.Ordinal))
        {
            return;
        }

        options.Hosting.OriginRuleCookieNames = [.. names, options.Auth.CookieName];
    }
}