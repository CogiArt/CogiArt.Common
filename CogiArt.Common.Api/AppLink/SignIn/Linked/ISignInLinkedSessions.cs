// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.AspNetCore.Http;

namespace CogiArt.Common.Api.AppLink.SignIn.Linked;

/// <summary>The sessions the shared sign-in works on. It opens and ends them only through this.</summary>
public interface ISignInLinkedSessions
{
    Task<bool> IsActiveAsync(Guid sessionId);

    Task RevokeAsync(Guid sessionId);

    /// <returns>Null when it is no session of an emergency link kept by the app itself; false when it was one and ended now</returns>
    Task<bool?> EmergencyHoldsAsync(Guid sessionId, CancellationToken cancellationToken);

    /// <summary>The source revoked the link.</summary>
    Task RevokeForLinkAsync();

    /// <summary>The source no longer accepts the link: what was derived from it ends.</summary>
    Task RevokeDerivedAsync();

    /// <summary>Removes what is kept about derived sessions that have ended for good.</summary>
    Task TidyAsync();

    /// <summary>A restricted session can be held here.</summary>
    bool AcceptsRestricted { get; }

    /// <param name="linkId">The link the answer came over</param>
    /// <param name="signalUtc">When the owner signed out everywhere at the source; null when the answer names no such moment</param>
    Task SignedOutEverywhereAsync(Guid linkId, DateTime? signalUtc);

    /// <summary>False when the number of the owner's credentials at the source is not asked for.</summary>
    bool FollowsCredentials { get; }

    /// <returns>The last number stored for this link; null before the first one</returns>
    Task<long?> CredentialVersionAsync(Guid linkId);

    /// <summary>The source named its number. Another one than before ends the derived sessions, and the app may tell its owner.</summary>
    /// <param name="link">The link the answer came over</param>
    /// <param name="known">The number stored when the question was sent; the answer counts only while that is still so</param>
    /// <param name="version">The number in the answer</param>
    /// <returns>True when it dropped the open attempts, once</returns>
    Task<bool> FollowCredentialsAsync(SignInActiveLink link, long? known, long version);

    /// <summary>True when the owner is told that a link was ended at the source.</summary>
    bool ReportsLinkEnd { get; }

    /// <returns>A value that changes with the owner's credential; null without an owner</returns>
    Task<string?> OwnerStampAsync(CancellationToken cancellationToken);

    /// <returns>True when the request already carries a valid session</returns>
    Task<bool> HasSessionAsync(HttpContext http);

    /// <returns>The valid session of the request; null without one, and where no proof is taken from the source</returns>
    Task<SignInAppSession?> CurrentSessionAsync(HttpContext http, CancellationToken cancellationToken);

    /// <summary>The owner's proof at the source for this session; never for a restricted or ended one.</summary>
    Task<bool> ConfirmAtSourceAsync(Guid sessionId, DateTime confirmedUtc);

    /// <summary>Stores a derived session, never a fresh one.</summary>
    /// <returns>The session's secret; null when it was not stored</returns>
    Task<string?> AddAsync(HttpContext http, Guid sessionId, DateTime sourceEndsUtc, string ownerStamp, bool restricted);

    /// <summary>Hands the stored session's secret to the browser and records the sign-in.</summary>
    Task SignInAsync(HttpContext http, Guid sessionId, string secret);
}
