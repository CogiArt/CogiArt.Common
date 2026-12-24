// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink.SignIn.Linked;
using CogiArt.Common.Api.Auth.Sessions;
using CogiArt.Common.Api.Auth.Web;
using CogiArt.Common.Api.Core;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;

namespace CogiArt.Common.Api.AppLink.SignIn.Emergency;

/// <summary>
/// Signs a browser in with an emergency link, without asking the house. A revocation that is noted but not applied yet is applied first:
/// afterwards it would end the new session and the link would be used up.
/// </summary>
/// <param name="keeper">Applies a noted revocation</param>
/// <param name="links">Uses the link and opens the session</param>
/// <param name="file">The page on this computer that led here</param>
/// <param name="options">The app's setting of the sign-in at the house</param>
/// <param name="time">The clock</param>
public sealed class EmergencyLinkSignIn(
    SignInSessionKeeper keeper, IEmergencyLinkRepository links, EmergencyLinkFile file, IOptions<CogiArtCommonOptions> options, TimeProvider time)
{
    /// <param name="http">The request, which gets the session cookie</param>
    /// <param name="text">The presented value</param>
    /// <returns>True when this browser is signed in now; one that was already uses no link up</returns>
    public async Task<bool> SignInAsync(HttpContext http, string? text, CancellationToken cancellationToken)
    {
        await keeper.ApplyRevocationAsync(cancellationToken);
        if (await OwnerCookieSession.ReadAsync(http) is not null)
        {
            return true;
        }

        if (SignInRandomValue.Decode(text) is not { } value)
        {
            return false;
        }

        var now = time.GetUtcNow().UtcDateTime;
        var ends = now + EmergencyLinkRules.SessionLifetime;
        var token = OwnerSessionTokens.New();
        var device = SignInDeviceReader.Read(http);
        var session = new OwnerSession
        {
            Id = Guid.NewGuid(),
            OwnerId = SingleOwnerId.OwnerId,
            TokenHash = token.Hash,
            AuthMethod = OwnerAuthMethod.EmergencyLink,
            RecoveryRestricted = true,
            CreatedUtc = now,
            LastSeenUtc = now,
            AuthenticatedUtc = DateTime.UnixEpoch,
            IdleExpiresUtc = ends,
            AbsoluteExpiresUtc = ends,
            DevicePlatform = device.Platform,
            DeviceBrowser = device.Browser,
            CreatedIp = device.Ip,
        };
        if (!await links.UseAsync(SignInRandomValue.Hash(value), session, options.Value.Auth.SignInAtHouse))
        {
            return false;
        }

        file.Remove();
        await http.SignInOwnerAsync(token.PlainToken);
        return true;
    }
}
