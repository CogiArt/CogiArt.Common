// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Claims;
using CogiArt.Common.Api.Auth.Accounts;
using CogiArt.Common.Api.Auth.Sessions;
using CogiArt.Common.Api.Core;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;

namespace CogiArt.Common.Api.Auth.Web;

/// <summary>
/// Cookie events of the owner session: a missing or refused session is answered with a status code (401, 403) instead of a redirect, and
/// every cookie is checked against the server-side session row on every request (<see cref="OwnerSessionValidator"/>), so a revoked, idle
/// or too old session, a removed owner or a cookie without the session claim ends at once and its cookie is deleted. A valid session is
/// put on the request as <see cref="OwnerSessionFeature"/>. In the server mode (unless <c>Auth.AllowPasswordOnlyInServerMode</c>) a session
/// counts only while the owner has an authenticator (one more read per request). Resolved per request (<c>EventsType</c>).
/// </summary>
/// <param name="validator">Checks the session id against the session rows</param>
/// <param name="owners">Reads whether the owner has an authenticator (server mode)</param>
/// <param name="options">The Auth options: the scheme and the claim type</param>
/// <param name="gates">Further conditions on a session, for example the shared sign-in's</param>
public sealed class OwnerCookieEvents(
    OwnerSessionValidator validator, IOwnerAccountRepository owners, IOptions<CogiArtCommonOptions> options,
    IEnumerable<IOwnerSessionGate> gates)
    : CookieAuthenticationEvents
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
        var owner = session is null ? null : await owners.FindAsync(context.HttpContext.RequestAborted);
        var atHouse = auth.SignsInAtHouse(owner);
        if (session is not null && OwnerRulesHold(session, owner, atHouse) && await GatesHoldAsync(context.HttpContext, session))
        {
            context.HttpContext.Features.Set(new OwnerSessionFeature(session) { AtHouse = atHouse });
            return;
        }

        context.RejectPrincipal();
        await context.HttpContext.SignOutAsync(auth.SchemeName);
    }

    private async Task<bool> GatesHoldAsync(HttpContext context, ValidatedOwnerSession session)
    {
        foreach (var gate in gates)
        {
            if (!await gate.HoldsAsync(context, session, context.RequestAborted))
            {
                return false;
            }
        }

        return true;
    }

    // At the house only what the house or an emergency link opened counts, and such a link nowhere else; otherwise a server owner needs the authenticator.
    private bool OwnerRulesHold(ValidatedOwnerSession session, OwnerAccount? owner, bool atHouse)
    {
        var common = options.Value;
        if (atHouse)
        {
            return session.AuthMethod is OwnerAuthMethod.Linked or OwnerAuthMethod.EmergencyLink;
        }

        if (session.AuthMethod == OwnerAuthMethod.EmergencyLink)
        {
            return false;
        }

        return !common.Auth.NeedsAuthenticatorAtSetup(common.Hosting) || owner?.HasTotp == true;
    }
}