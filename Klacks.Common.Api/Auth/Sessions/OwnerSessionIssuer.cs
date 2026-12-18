// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Common.Api.Core;

namespace Klacks.Common.Api.Auth.Sessions;

/// <summary>
/// Opens a new server-side session after a successful sign-in: a new random id for every sign-in (no session fixation), the idle end
/// <see cref="OwnerSessionDefaults.IdleHours"/> hours and the absolute end <see cref="OwnerSessionDefaults.AbsoluteDays"/> days ahead, the
/// sign-in time as the base of the freshness rule. The row is added only while the password hash the sign-in was checked against is still
/// stored. All times are UTC from <see cref="TimeProvider"/>.
/// </summary>
/// <param name="sessions">Stores the new session</param>
/// <param name="time">The time of the sign-in</param>
public sealed class OwnerSessionIssuer(IOwnerSessionRepository sessions, TimeProvider time)
{
    /// <param name="verifiedPasswordHash">The stored hash the password was checked against</param>
    /// <param name="method">How the owner signed in</param>
    /// <param name="device">The device and address of the sign-in</param>
    /// <param name="replacedSessionId">The session of the cookie the sign-in came with; null without a valid cookie</param>
    /// <returns>The row id and the session id for the cookie, or null when the password changed meanwhile</returns>
    public async Task<OpenedOwnerSession?> OpenAsync(string verifiedPasswordHash, OwnerAuthMethod method, SignInDevice device, Guid? replacedSessionId)
    {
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
            IdleExpiresUtc = now.AddHours(OwnerSessionDefaults.IdleHours),
            AbsoluteExpiresUtc = now.AddDays(OwnerSessionDefaults.AbsoluteDays),
            DevicePlatform = device.Platform,
            DeviceBrowser = device.Browser,
            CreatedIp = device.Ip,
        };

        return await sessions.AddAsync(session, verifiedPasswordHash, OwnerSessionDefaults.MaxActive, replacedSessionId)
            ? new OpenedOwnerSession(session.Id, token.PlainToken)
            : null;
    }
}