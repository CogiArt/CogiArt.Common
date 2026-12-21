// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Claims;
using CogiArt.Common.Api.Core;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace CogiArt.Common.Api.Auth.Web;

/// <summary>
/// Writes the persistent session cookie of a new owner session: a principal with the fixed owner name and the random session id (the
/// cookie carries it, the database only its hash).
/// </summary>
public static class OwnerCookieSignIn
{
    public const string OwnerName = "owner";

    /// <param name="context">The request that opened the session</param>
    /// <param name="sessionToken">The session id of the new session</param>
    public static Task SignInOwnerAsync(this HttpContext context, string sessionToken)
    {
        var auth = context.RequestServices.GetRequiredService<IOptions<CogiArtCommonOptions>>().Value.Auth;
        var principal = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(ClaimTypes.Name, OwnerName), new Claim(auth.SessionClaimType, sessionToken)], auth.SchemeName));
        return context.SignInAsync(auth.SchemeName, principal, new AuthenticationProperties { IsPersistent = true });
    }
}