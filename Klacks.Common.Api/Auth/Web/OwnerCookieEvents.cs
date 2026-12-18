// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Claims;
using Klacks.Common.Api.Auth.Sessions;
using Klacks.Common.Api.Core;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;

namespace Klacks.Common.Api.Auth.Web;

/// <summary>
/// Cookie events of the owner session: a missing or refused session is answered with a status code (401, 403) instead of a redirect, and
/// every cookie is checked against the server-side session row on every request (<see cref="OwnerSessionValidator"/>), so a revoked, idle
/// or too old session, a removed owner or a cookie without the session claim ends at once and its cookie is deleted. A valid session is
/// put on the request as <see cref="OwnerSessionFeature"/>. Resolved per request (<c>EventsType</c>).
/// </summary>
/// <param name="validator">Checks the session id against the session rows</param>
/// <param name="options">The Auth options: the scheme and the claim type</param>
public sealed class OwnerCookieEvents(OwnerSessionValidator validator, IOptions<KlacksCommonOptions> options) : CookieAuthenticationEvents
{
    public override Task RedirectToLogin(RedirectContext<CookieAuthenticationOptions> context)
    {
        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        return Task.CompletedTask;
    }

    public override Task RedirectToAccessDenied(RedirectContext<CookieAuthenticationOptions> context)
    {
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        return Task.CompletedTask;
    }

    public override async Task ValidatePrincipal(CookieValidatePrincipalContext context)
    {
        var auth = options.Value.Auth;
        var token = context.Principal?.FindFirstValue(auth.SessionClaimType);
        var session = await validator.ValidateAsync(token, context.HttpContext.RequestAborted);
        if (session is not null)
        {
            context.HttpContext.Features.Set(new OwnerSessionFeature(session));
            return;
        }

        context.RejectPrincipal();
        await context.HttpContext.SignOutAsync(auth.SchemeName);
    }
}