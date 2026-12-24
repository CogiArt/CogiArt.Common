// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Auth.Sessions;

/// <summary>Stores something for the owner only while the session that asks for it holds.</summary>
internal interface IOwnerSessionWrite
{
    /// <summary>
    /// Runs <paramref name="store"/> in one transaction with the check, under the lock of the owner row. What it writes must go through
    /// the app's database context of the same scope.
    /// </summary>
    /// <param name="sessionId">The session that asks</param>
    /// <param name="verifiedCredentialVersion">The credential version read when the request began</param>
    /// <param name="store">Writes; not called when the session ended or the number moved</param>
    /// <returns>False when nothing was stored</returns>
    Task<bool> StoreAsync(Guid sessionId, long verifiedCredentialVersion, Func<Task> store);
}
