// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.AspNetCore.Http;

namespace CogiArt.Common.Api.AppLink.SignIn.Linked;

/// <summary>
/// The sessions of an app that takes only the sign-in from a source and keeps its own sessions (AppLink.SignInOnlyEnabled).
/// "Derived" is a session opened through this interface, "own" one the app opened with its own sign-in. The app registers its
/// implementation before AddCogiArtCommon, asks <see cref="SignInSessionKeeper.HoldsAsync(HttpContext, Guid, bool, CancellationToken)"/>
/// on every request of every session, own ones too, and calls <see cref="SignInSessionKeeper.SigningOutAsync(HttpContext, Guid?)"/>
/// when a session signs out.
///
/// The rules below are part of the contract; <see cref="SignInAppSessionsContract"/> checks those that can be checked from outside.
/// 1. The sign-in through the source alone never makes a session fresh, and never counts as confirmed with a passkey. A right proof
///    given afterwards, at the source (<see cref="ConfirmAtSourceAsync"/>), at the app's own door or with its passkey, may make it
///    fresh for the usual time, never a restricted session.
/// 2. A derived session ends no later than the moment it is given.
/// 3. When the app limits how many sessions there are, a derived session displaces only derived ones, never an own one.
/// 4. All derived sessions share one brake for proofs of their own (password, code), apart from the brake of the sign-in itself:
///    a new derived session gives no new tries.
/// 5. Nothing here ever changes the app's own credentials.
/// 6. Derived sessions have their own way of opening; the app's issuer for its own sign-ins (which marks them fresh and displaces any
///    session) is not used.
/// 7. A derived session alone never disconnects the app: <see cref="SignInOnlyLink"/> is called behind the app's own proof.
/// </summary>
public interface ISignInAppSessions
{
    /// <returns>A value that changes with the owner's credential; null without an owner</returns>
    Task<string?> OwnerStampAsync(CancellationToken cancellationToken);

    /// <returns>True when the request already carries a valid session, derived or own</returns>
    Task<bool> HasSessionAsync(HttpContext http);

    /// <summary>
    /// The valid session of this request, derived or own, after the checks every other request of the app makes. An app that takes the
    /// owner's proof from the source implements it together with <see cref="ConfirmAtSourceAsync"/>.
    /// </summary>
    /// <returns>Null without a session, and in an app that takes no such proof</returns>
    Task<SignInAppSession?> CurrentSessionAsync(HttpContext http, CancellationToken cancellationToken) =>
        Task.FromResult<SignInAppSession?>(null);

    /// <summary>
    /// The owner proved password and code at the source for this one session. One conditional update, "active and not restricted", of
    /// the time of its last confirmation; never of its id, its end or its passkey mark.
    /// </summary>
    /// <returns>True when the session is fresh now; false in an app that takes no such proof</returns>
    Task<bool> ConfirmAtSourceAsync(Guid sessionId, DateTime confirmedUtc) => Task.FromResult(false);

    /// <summary>Stores a derived session, unless the owner's stamp is no longer <paramref name="ownerStamp"/>.</summary>
    /// <returns>The session's secret; null when it was not stored</returns>
    Task<string?> AddDerivedAsync(HttpContext http, Guid sessionId, DateTime endsAtLatestUtc, string ownerStamp);

    /// <summary>
    /// True when the app can hold restricted sessions: opened after an emergency way at the source, they reach only what an emergency
    /// sign-in of the app reaches and never become fresh. An app that leaves this false gets no restricted sign-in.
    /// </summary>
    bool AcceptsRestricted => false;

    /// <summary>Like <see cref="AddDerivedAsync"/>, for a restricted session. Called only when <see cref="AcceptsRestricted"/>.</summary>
    Task<string?> AddRestrictedDerivedAsync(HttpContext http, Guid sessionId, DateTime endsAtLatestUtc, string ownerStamp) =>
        Task.FromResult<string?>(null);

    /// <summary>Hands the stored session's secret to the browser and logs the sign-in.</summary>
    Task SignInDerivedAsync(HttpContext http, Guid sessionId, string secret);

    Task<bool> IsActiveAsync(Guid sessionId);

    /// <summary>Ends one derived session.</summary>
    Task RevokeDerivedAsync(Guid sessionId);

    /// <summary>Ends the derived sessions opened up to that moment. Never an own one.</summary>
    Task EndDerivedOpenedUntilAsync(DateTime untilUtc);

    /// <summary>
    /// The owner signed out everywhere at the source: ends the own sessions opened up to that moment and writes it to the sign-in log.
    /// The library calls this at most once a day.
    /// </summary>
    Task EndOwnOpenedUntilAsync(DateTime untilUtc);

    /// <summary>
    /// The owner signed out everywhere at the source again within a day: the own sessions stay open. The library calls this once per
    /// such day; the app writes it to its log and says it to the owner.
    /// </summary>
    Task OwnSessionsKeptAsync(DateTime signalUtc);
}
