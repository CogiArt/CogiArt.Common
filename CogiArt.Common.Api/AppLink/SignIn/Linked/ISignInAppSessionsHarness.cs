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

    /// <summary>
    /// False when the app has no sign-in of its own any more. To be said outright: the contract then demands that one is refused,
    /// and a door the app still opens fails it, as does a declared door that opens for nobody.
    /// </summary>
    bool HasOwnDoor { get; }

    /// <summary>Signs in at the app's own door with what would be the owner's right credential.</summary>
    /// <returns>True when the app let it in</returns>
    Task<bool> OwnSignInIsAcceptedAsync();

    /// <returns>True when the app treats that session as a restricted one</returns>
    Task<bool> IsRestrictedAsync(Guid sessionId);

    /// <summary>Offers a wrong proof of the owner from that session.</summary>
    /// <returns>True when it was still checked; false when a brake refused it unchecked</returns>
    Task<bool> WrongProofIsCheckedAsync(Guid sessionId);
}
