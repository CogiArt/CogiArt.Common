// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.SignIn.Emergency;

/// <summary>
/// The emergency links of an app with sessions of its own. The row of the link decides whether its session holds, so an end reaches the
/// session also when the app missed it.
/// </summary>
public interface IEmergencyLinkAppRepository : IEmergencyLinkRepository
{
    /// <summary>Uses the link for a session the app opens next.</summary>
    /// <returns>False when no open link has this hash</returns>
    Task<bool> ClaimAsync(string valueHash, Guid sessionId, DateTime nowUtc);

    /// <summary>The app opened no session: the link can be used again, unless it was ended or a newer one was created meanwhile.</summary>
    Task ReleaseAsync(Guid sessionId, DateTime nowUtc);

    /// <returns>Null when no link opened this session; true while its link is not ended and it is within its fixed time</returns>
    Task<bool?> HoldsAsync(Guid sessionId, DateTime nowUtc, CancellationToken cancellationToken);

    /// <summary>Ends the sessions of earlier links.</summary>
    Task EndOthersAsync(Guid sessionId, DateTime nowUtc);

    /// <summary>Ends one session.</summary>
    Task EndSessionAsync(Guid sessionId, DateTime nowUtc);

    /// <summary>Ends the links created up to that moment, with the session of a used one.</summary>
    Task EndCreatedUntilAsync(DateTime createdUntilUtc, DateTime nowUtc);
}
