// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Common.Api.Auth.Accounts;
using Klacks.Common.Api.Auth.Maintenance;
using Klacks.Common.Api.Auth.SecondFactor;
using Klacks.Common.Api.Auth.Sessions;
using Klacks.Common.Api.Auth.Setup;
using Klacks.Common.Api.Auth.SignInLog;
using Klacks.Common.Api.Auth.Throttle;
using Klacks.Common.Api.Auth.Web;
using Klacks.Common.Api.Core;
using Klacks.Common.Api.Hosting;
using Klacks.Common.Api.Auth.Mcp;
using Klacks.Common.Api.Mcp.Tokens;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace Klacks.Common.Api.Auth;

/// <summary>
/// Registers the Auth area (only when <see cref="KcAuthOptions.Enabled"/> is set in the <c>AddKlacksCommon</c> callback): the cookie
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
    internal static IServiceCollection AddKlacksCommonAuth<TContext>(this IServiceCollection services, string schemeName)
        where TContext : DbContext
    {
        services.PostConfigure<KlacksCommonOptions>(AddSessionCookieToOriginRule);
        services.TryAddSingleton<IOwnerPasswordHasher, AspNetOwnerPasswordHasher>();
        services.AddSingleton<ISetupCodeGate, SetupCodeGate>();
        services.AddSingleton<KcAuthFloodGate>();
        services.AddHostedService<OwnerEndpointCheckService>();
        services.AddHostedService<SetupCodeStartupService>();
        services.AddHostedService<AuthSweepService>();
        services.AddScoped<IOwnerReset, OwnerReset<TContext>>();
        services.AddScoped<IOwnerAccountRepository, OwnerAccountRepository<TContext>>();
        services.AddScoped<IOwnerSessionRepository, OwnerSessionRepository<TContext>>();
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
        services.AddAuthentication().AddCookie(schemeName);
        services.AddOptions<CookieAuthenticationOptions>(schemeName).Configure<IOptions<KlacksCommonOptions>>(ConfigureCookie);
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

    private static void ConfigureCookie(CookieAuthenticationOptions cookie, IOptions<KlacksCommonOptions> options)
    {
        var common = options.Value;
        KcHostingCookies.Apply(cookie.Cookie, common.Auth.CookieName, common.Hosting.Mode);
        cookie.ExpireTimeSpan = TimeSpan.FromDays(OwnerSessionDefaults.AbsoluteDays);
        cookie.SlidingExpiration = false;
        cookie.EventsType = typeof(OwnerCookieEvents);
    }

    private static void AddSessionCookieToOriginRule(KlacksCommonOptions options)
    {
        var names = options.Hosting.OriginRuleCookieNames ?? [];
        if (!options.Auth.Enabled || names.Count == 0 || names.Contains(options.Auth.CookieName, StringComparer.Ordinal))
        {
            return;
        }

        options.Hosting.OriginRuleCookieNames = [.. names, options.Auth.CookieName];
    }
}