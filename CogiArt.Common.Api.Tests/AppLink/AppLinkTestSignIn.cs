// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Tests.Mcp;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace CogiArt.Common.Api.Tests.AppLink;

/// <summary>A test app's own sign-in: the test owner scheme and a "fresh sign-in" policy that a header makes stale.</summary>
internal static class AppLinkTestSignIn
{
    internal const string FreshPolicy = "tests.fresh";
    internal const string StaleHeader = "X-Test-Stale";

    internal static IServiceCollection AddAppLinkTestSignIn(this IServiceCollection services)
    {
        services.AddAuthorization(options => options.AddPolicy(FreshPolicy, policy => policy.RequireAssertion(
            context => context.Resource is HttpContext http && !http.Request.Headers.ContainsKey(StaleHeader))));
        services.AddAuthentication()
            .AddScheme<AuthenticationSchemeOptions, TestOwnerAuthenticationHandler>(
                TestOwnerAuthenticationHandler.SchemeName, configureOptions: null);
        return services;
    }
}
