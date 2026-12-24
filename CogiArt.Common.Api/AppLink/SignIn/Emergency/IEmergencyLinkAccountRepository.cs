// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth.Sessions;

namespace CogiArt.Common.Api.AppLink.SignIn.Emergency;

/// <summary>
/// The emergency links of an app with the library's sessions. Every call that writes is one transaction under the lock of the owner row,
/// which it never changes.
/// </summary>
public interface IEmergencyLinkAccountRepository : IEmergencyLinkRepository
{
    /// <summary>
    /// Uses the link and opens its session: the earlier emergency session ends, and the sign-in log gets its entry. When a step fails,
    /// none counts and the link can still be used.
    /// </summary>
    /// <param name="valueHash">The hash of the presented value</param>
    /// <param name="session">The session to open</param>
    /// <param name="atHouseBySetting">The app's setting says that the owner signs in at the house</param>
    /// <returns>False when no open link has this hash or the owner does not sign in at the house</returns>
    Task<bool> UseAsync(string valueHash, OwnerSession session, bool atHouseBySetting);
}
