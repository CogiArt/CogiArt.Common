// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink.SignIn.Linked;
using Microsoft.AspNetCore.Http;

namespace CogiArt.Common.Api.AppLink.SignIn.Emergency;

/// <summary>
/// The use of an emergency link in an app with sessions of its own: the library uses the link, the app opens the session. When the app
/// opens none, the link can still be used.
/// </summary>
/// <param name="keeper">Applies a noted revocation</param>
/// <param name="app">The app's sessions</param>
/// <param name="owner">Whether the app gives emergency links now</param>
/// <param name="links">The links</param>
/// <param name="file">The page on this computer that led here</param>
/// <param name="time">The clock</param>
public sealed class EmergencyLinkAppSignIn(
    SignInSessionKeeper keeper, ISignInAppSessions app, IEmergencyLinkOwner owner, IEmergencyLinkAppRepository links, EmergencyLinkFile file,
    TimeProvider time) : IEmergencyLinkSignIn
{
    public async Task<bool> SignInAsync(HttpContext http, string? text, CancellationToken cancellationToken)
    {
        await keeper.ApplyRevocationAsync(cancellationToken);
        var now = time.GetUtcNow().UtcDateTime;
        if (await app.EmergencySessionOfAsync(http) is { } present
                ? await links.HoldsAsync(present, now, cancellationToken) == true && await app.IsActiveAsync(present)
                : await app.HasSessionAsync(http))
        {
            return true;
        }

        if (SignInRandomValue.Decode(text) is not { } value || await owner.RefusalAsync() is not null
            || await app.OwnerStampAsync(cancellationToken) is not { } stamp)
        {
            return false;
        }

        var session = new EmergencyLinkSession(Guid.NewGuid(), now, now + EmergencyLinkRules.SessionLifetime);
        if (!await links.ClaimAsync(SignInRandomValue.Hash(value), session.Id, now))
        {
            return false;
        }

        string? secret = null;
        try
        {
            secret = await app.AddEmergencyAsync(http, session, stamp);
        }
        finally
        {
            if (secret is null)
            {
                await links.ReleaseAsync(session.Id, time.GetUtcNow().UtcDateTime);
            }
        }

        if (secret is null)
        {
            return false;
        }

        await links.EndOthersAsync(session.Id, now);
        file.Remove();
        await app.SignInEmergencyAsync(http, session.Id, secret);
        return true;
    }
}
