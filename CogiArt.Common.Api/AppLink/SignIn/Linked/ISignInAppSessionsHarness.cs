// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.AspNetCore.Http;

namespace CogiArt.Common.Api.AppLink.SignIn.Linked;

/// <summary>What <see cref="SignInAppSessionsContract"/> needs of an app's test setup, beyond the sessions themselves.</summary>
public interface ISignInAppSessionsHarness
{
    ISignInAppSessions Sessions { get; }

    /// <summary>How many sessions the app keeps at most; 0 without a limit.</summary>
    int SessionLimit { get; }

    /// <returns>A new request, as from a browser without a session</returns>
    HttpContext NewRequest();

    /// <returns>A session opened with the app's own sign-in</returns>
    Task<Guid> OpenOwnAsync();

    /// <returns>True when the session counts as freshly confirmed, by password, code or passkey</returns>
    Task<bool> IsFreshAsync(Guid sessionId);

    /// <returns>The latest end the app has stored for that session</returns>
    Task<DateTime> EndsAtAsync(Guid sessionId);

    /// <returns>True when a sign-in with the app's own credential is still checked; false when a brake refuses it unchecked</returns>
    Task<bool> OwnSignInIsCheckedAsync();

    /// <summary>False when the app gives up its own sign-in once the owner comes from the house.</summary>
    bool HasOwnDoor { get; }

    /// <summary>
    /// What a mark of the house does to each way. A way declared shut is tried with the same right credential: without a mark it has
    /// to be accepted, with each mark alone and with both it has to be refused.
    /// </summary>
    SignInOwnWayState OwnWay(SignInOwnWay way);

    /// <summary>Puts the app's two marks of an owner who comes from the house; an app with a door of its own may ignore it.</summary>
    /// <param name="setting">The installation setting</param>
    /// <param name="row">The mark beside the owner's data</param>
    Task SetHouseMarksAsync(bool setting, bool row);

    /// <summary>
    /// Takes one way of the app's own door with what would be the owner's right credential, from a state in which only the marks can
    /// stand against it (for the setup: no owner yet; the owner is put back afterwards). Ways declared open are not asked, except
    /// <see cref="SignInOwnWay.SignIn"/>.
    /// </summary>
    /// <returns>True when the app let it through</returns>
    Task<bool> OwnDoorAcceptsAsync(SignInOwnWay way);

    /// <returns>True when the app treats that session as a restricted one</returns>
    Task<bool> IsRestrictedAsync(Guid sessionId);

    /// <summary>True when the app implements <see cref="ISignInAppSessions.ConfirmAtSourceAsync"/> and its companion.</summary>
    bool TakesProofOfHouse => false;

    /// <returns>True when that session counts as confirmed with a passkey</returns>
    Task<bool> IsConfirmedByPasskeyAsync(Guid sessionId) => Task.FromResult(false);

    /// <summary>Offers a wrong proof of the owner from that session.</summary>
    /// <returns>True when it was still checked; false when a brake refused it unchecked</returns>
    Task<bool> WrongProofIsCheckedAsync(Guid sessionId);

    /// <summary>Asked only when the app holds sessions of emergency links.</summary>
    /// <returns>True when that session could add a passkey</returns>
    Task<bool> MayAddPasskeyAsync(Guid sessionId) => Task.FromResult(true);

    /// <returns>What the app's session state names as the origin of that session</returns>
    Task<string?> SignedInViaAsync(Guid sessionId) => Task.FromResult<string?>(null);

    /// <summary>Offers the right proof of the owner from that session.</summary>
    /// <returns>True when the session counts as freshly confirmed afterwards</returns>
    Task<bool> IsFreshAfterRightProofAsync(Guid sessionId) => Task.FromResult(true);

    /// <returns>A request that carries that session, as its browser sends it</returns>
    Task<HttpContext> RequestWithAsync(Guid sessionId) => Task.FromResult(NewRequest());

    /// <summary>Every endpoint of the running app.</summary>
    IEnumerable<Endpoint> Endpoints => [];

    /// <summary>Calls an endpoint of <see cref="Endpoints"/> with that session.</summary>
    /// <returns>True when the app refused it before the route did anything</returns>
    Task<bool> IsRefusedAsync(Guid sessionId, Endpoint endpoint) => Task.FromResult(false);

    /// <summary>Signs in at the app's own door. Asked only when <see cref="HasOwnDoor"/>.</summary>
    /// <returns>True when the app called <see cref="Emergency.IEmergencyLinkRepository.RevokeAllAsync"/> for it</returns>
    Task<bool> OwnSignInEndsEmergencyLinksAsync() => Task.FromResult(false);
}
