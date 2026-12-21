// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth.Sessions;
using CogiArt.Common.Api.Core;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace CogiArt.Common.Api.Auth.Web;

/// <summary>
/// Reads the owner session of a request on a route that does not require it (state, sign-in, sign-out): authenticates the Auth scheme
/// explicitly, whatever the app's default scheme is, so the cookie is checked against the session rows like on an owner route.
/// </summary>
public static class OwnerCookieSession
{
    /// <param name="context">The request</param>
    /// <returns>The validated session, or null without a valid session cookie</returns>
    public static async Task<ValidatedOwnerSession?> ReadAsync(HttpContext context)
    {
        if (OwnerSessionFeature.Of(context) is { } known)
        {
            return known;
        }

        var scheme = context.RequestServices.GetRequiredService<IOptions<CogiArtCommonOptions>>().Value.Auth.SchemeName;
        var result = await context.AuthenticateAsync(scheme);
        return result.Succeeded ? OwnerSessionFeature.Of(context) : null;
    }
}