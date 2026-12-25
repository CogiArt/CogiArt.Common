// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink.SignIn.Emergency;
using CogiArt.Common.Api.Auth;
using CogiArt.Common.Api.Core.Notices;
using Microsoft.AspNetCore.Http;

namespace CogiArt.Common.Api.AppLink.SignIn.Linked;

/// <summary>
/// The sessions of an app that takes only the sign-in from a source and keeps its own sessions (AppLink.SignInOnlyEnabled).
/// "Derived" is a session opened through this interface, "own" one the app opened with its own sign-in. The app registers its
/// implementation before AddCogiArtCommon, asks <see cref="SignInSessionKeeper.HoldsAsync(HttpContext, Guid, bool, CancellationToken)"/>
/// on every request of every session, own ones too, and calls <see cref="SignInSessionKeeper.SigningOutAsync(HttpContext, Guid?)"/>
/// when a session signs out. It registers an <see cref="IAppSessionRestriction"/> as well.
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
/// 8. The session of an emergency link is neither derived nor own: only <see cref="RevokeEmergencyAsync"/> ends it early. It is restricted
///    like one after an emergency way at the source, on every route the app keeps from such a session (the library's too), never becomes
///    fresh, adds no passkey, names its origin "EmergencyLink" and ends at the moment given. It always finds a place, also when own
///    sessions fill every one, and displaces none of them. After a sign-in at a door of its own the app calls
///    <see cref="IEmergencyLinkRepository.RevokeAllAsync"/>, as the library does after one at the source.
/// </summary>
public interface ISignInAppSessions
{
    /// <returns>A value that changes with the owner's credential; null without an owner</returns>
    Task<string?> OwnerStampAsync(CancellationToken cancellationToken);

    /// <returns>True when the request already carries a valid session, derived or own</returns>
    Task<bool> HasSessionAsync(HttpContext http);

    /// <summary>
    /// The valid session of this request, derived or own, after the checks every other request of the app makes. An app that takes the
    /// owner's proof from the source implements it together with <see cref="ConfirmAtSourceAsync"/>. The list of the other apps
    /// (<see cref="SignInRoutes.Apps"/>) goes to every session it returns that is not restricted, an own one included.
    /// </summary>
    /// <returns>Null without a session, and in an app that takes no such proof; such an app also shows no other apps</returns>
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

    /// <summary>
    /// True when the app tells its owner about the source: the password, the authenticator or the recovery codes there were changed or
    /// the owner signed out everywhere, the link was ended there, the source cannot be reached or hides that number, it answers again. The
    /// library then asks the source at the start and every
    /// five minutes and hands the notices to the app's <see cref="IOwnerSecurityNotices"/>, which has to be registered.
    /// </summary>
    bool ReportsHouseChanges => false;

    /// <summary>
    /// True when the app holds the session of an emergency link (rule 8) and implements every member below. An app that leaves this false
    /// gives no emergency link.
    /// </summary>
    bool AcceptsEmergencyLink => false;

    /// <returns>True when the owner signs in at the source and not at a door of this app</returns>
    Task<bool> OwnerComesFromHouseAsync(CancellationToken cancellationToken) => Task.FromResult(false);

    /// <summary>A link was created: the app writes it to its log and tells the owner in its way.</summary>
    Task EmergencyLinkCreatedAsync(DateTime createdUtc) => Task.CompletedTask;

    /// <summary>Stores the session of an emergency link, unless the owner's stamp is no longer <paramref name="ownerStamp"/>.</summary>
    /// <returns>The session's secret; null when it was not stored, and the link can then be used again</returns>
    Task<string?> AddEmergencyAsync(HttpContext http, EmergencyLinkSession session, string ownerStamp) => Task.FromResult<string?>(null);

    /// <summary>Hands the stored session's secret to the browser, logs the use and tells the owner in the app's way.</summary>
    Task SignInEmergencyAsync(HttpContext http, Guid sessionId, string secret) => Task.CompletedTask;

    /// <returns>True for a stored session of an emergency link, ended or not</returns>
    Task<bool> IsEmergencyAsync(Guid sessionId) => Task.FromResult(false);

    /// <returns>The session of an emergency link this request carries; null for any other or none</returns>
    Task<Guid?> EmergencySessionOfAsync(HttpContext http) => Task.FromResult<Guid?>(null);

    /// <returns>True when the request carries a valid session that is not restricted: it may read and confirm the notices of used links</returns>
    Task<bool> HasUnrestrictedSessionAsync(HttpContext http) => Task.FromResult(false);

    /// <summary>
    /// Ends one session of an emergency link, whatever the clock says; never any other. Ending must work without Data Protection:
    /// <c>--emergency-link revoke-all</c> calls it without the key ring check, and in the server mode a new key cannot be created then.
    /// </summary>
    Task RevokeEmergencyAsync(Guid sessionId) => Task.CompletedTask;
}
