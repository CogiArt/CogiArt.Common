// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using Microsoft.Extensions.Options;

namespace CogiArt.Common.Api.Auth.Sessions;

/// <summary>
/// Opens a new server-side session after a successful sign-in: a new random id for every sign-in (no session fixation), the idle end
/// <see cref="OwnerSessionDefaults.IdleHours"/> hours and the absolute end <see cref="OwnerSessionDefaults.AbsoluteDays"/> days ahead, the
/// sign-in time as the base of the freshness rule, and the recovery restriction, fixed for the life of the session. The row is added
/// only while the credential version the sign-in was checked against is still stored; in the server mode (unless
/// <c>Auth.AllowPasswordOnlyInServerMode</c>) never for the password alone. All times are UTC from <see cref="TimeProvider"/>.
/// </summary>
/// <param name="sessions">Stores the new session</param>
/// <param name="time">The time of the sign-in</param>
/// <param name="options">The hosting mode and the Auth options</param>
public sealed class OwnerSessionIssuer(IOwnerSessionRepository sessions, TimeProvider time, IOptions<CogiArtCommonOptions>? options = null)
{
    /// <param name="verifiedCredentialVersion">The credential version of the owner row the sign-in was checked against</param>
    /// <param name="method">How the owner signed in</param>
    /// <param name="device">The device and address of the sign-in</param>
    /// <param name="replacedSessionId">The session of the cookie the sign-in came with; null without a valid cookie</param>
    /// <param name="recoveryRestricted">True for a sign-in on the recovery way (a recovery code); restricted sessions give way only to each
    /// other when the active places are full</param>
    /// <param name="recoveryCodeId">The recovery code this session uses up; null for any other way</param>
    /// <returns>The row id and the session id for the cookie, or null when the credential version changed or the code was used meanwhile, or no
    /// place is free</returns>
    public async Task<OpenedOwnerSession?> OpenAsync(
        long verifiedCredentialVersion, OwnerAuthMethod method, SignInDevice device, Guid? replacedSessionId, bool recoveryRestricted = false,
        Guid? recoveryCodeId = null)
    {
        var common = options?.Value;
        if (method == OwnerAuthMethod.Password && common is not null && common.Auth.NeedsAuthenticatorAtSetup(common.Hosting))
        {
            return null;
        }

        var now = time.GetUtcNow().UtcDateTime;
        var token = OwnerSessionTokens.New();
        var session = new OwnerSession
        {
            Id = Guid.NewGuid(),
            OwnerId = SingleOwnerId.OwnerId,
            TokenHash = token.Hash,
            AuthMethod = method,
            CreatedUtc = now,
            LastSeenUtc = now,
            AuthenticatedUtc = now,
            RecoveryRestricted = recoveryRestricted,
            IdleExpiresUtc = now.AddHours(OwnerSessionDefaults.IdleHours),
            AbsoluteExpiresUtc = now.AddDays(OwnerSessionDefaults.AbsoluteDays),
            DevicePlatform = device.Platform,
            DeviceBrowser = device.Browser,
            CreatedIp = device.Ip,
        };

        return await sessions.AddAsync(session, verifiedCredentialVersion, OwnerSessionDefaults.MaxActive, replacedSessionId, recoveryCodeId: recoveryCodeId)
            ? new OpenedOwnerSession(session.Id, token.PlainToken)
            : null;
    }
}