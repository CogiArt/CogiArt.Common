// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth.Accounts;
using CogiArt.Common.Api.Auth.Setup;
using CogiArt.Common.Api.Auth.Web;
using CogiArt.Common.Api.Core;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;
using JsonOptions = Microsoft.AspNetCore.Http.Json.JsonOptions;

namespace CogiArt.Common.Api.Auth.Endpoints;

/// <summary>
/// <c>GET api/session</c>: whether the owner must set up, sign in or is signed in (a cookie counts only with a valid session row), and
/// what the forms need. It names no owner data.
/// </summary>
public static class SessionStateEndpoint
{
    public static async Task<IResult> HandleAsync(
        HttpContext context, IOwnerAccountRepository owners, ISetupCodeGate gate, IOptions<CogiArtCommonOptions> options,
        IOptions<JsonOptions> json, CancellationToken cancellationToken)
    {
        var common = options.Value;
        var owner = await owners.FindAsync(cancellationToken);
        var session = owner is null ? null : await OwnerCookieSession.ReadAsync(context);
        var atHouse = common.Auth.SignsInAtHouse(owner);
        var state = owner is null && !atHouse ? SessionStates.SetupRequired
            : session is null ? SessionStates.SignedOut
            : SessionStates.SignedIn;
        var secondFactor = owner is null ? common.Auth.NeedsAuthenticatorAtSetup(common.Hosting) : owner.HasTotp;
        return Results.Json(
            new SessionStateSummary(
                state, OwnerPasswordRules.MinLength, OwnerPasswordRules.MaxLength, owner is null && !atHouse && gate.IsRequired, secondFactor && !atHouse, false,
                common.Hosting.IsServer, SessionSignInWays.Of(session),
                session?.RecoveryRestricted ?? false, atHouse),
            json.Value.SerializerOptions);
    }
}