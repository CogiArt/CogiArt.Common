// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Common.Api.Core;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Klacks.Common.Api.Auth;

/// <summary>
/// Registers the Auth area (only when <see cref="KcAuthOptions.Enabled"/> is set in the <c>AddKlacksCommon</c> callback). The session
/// cookie joins <see cref="Hosting.KcHostingOptions.OriginRuleCookieNames"/> when the app declared that list; an empty list stays empty,
/// so every cookie keeps counting (fail closed).
/// </summary>
internal static class AuthServiceCollectionExtensions
{
    /// <param name="services">The app's services</param>
    internal static IServiceCollection AddKlacksCommonAuth<TContext>(this IServiceCollection services)
        where TContext : DbContext
    {
        services.PostConfigure<KlacksCommonOptions>(AddSessionCookieToOriginRule);
        return services;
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