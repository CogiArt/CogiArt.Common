// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Auth.Sessions;

/// <summary>
/// Checks the session id of a request cookie against the server-side sessions on every request: the session must exist (by the SHA-256
/// of the id), be unrevoked, used within the idle time and younger than the absolute limit. A valid session slides its idle end; the row
/// is written at most once per <see cref="OwnerSessionDefaults.TouchIntervalSeconds"/> seconds. A revocation takes effect on the next request.
/// </summary>
/// <param name="sessions">Finds and touches the session</param>
/// <param name="time">The moment of the request</param>
public sealed class OwnerSessionValidator(IOwnerSessionRepository sessions, TimeProvider time)
{
    /// <param name="plainToken">The session id claim of the cookie, or null</param>
    /// <returns>The session, or null when the request has no valid session</returns>
    public async Task<ValidatedOwnerSession?> ValidateAsync(string? plainToken, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(plainToken))
        {
            return null;
        }

        var now = time.GetUtcNow().UtcDateTime;
        var session = await sessions.FindActiveByHashAsync(OwnerSessionTokens.Hash(plainToken), now, cancellationToken);
        if (session is null)
        {
            return null;
        }

        await sessions.TouchAsync(
            session.Id, now, now.AddHours(OwnerSessionDefaults.IdleHours), now.AddSeconds(-OwnerSessionDefaults.TouchIntervalSeconds), cancellationToken);
        return new ValidatedOwnerSession(session.Id, session.AuthenticatedUtc, session.AuthMethod, session.RecoveryRestricted);
    }
}