// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.LocalApps;

/// <summary>Whether this app has an owner. The Auth area answers it; an app with a sign-in of its own registers its own answer.</summary>
public interface ILocalAppOwner
{
    /// <returns>True when the owner signs in with a password of this app; false also for an owner who signs in at the house</returns>
    Task<bool> HasOwnPasswordAsync(CancellationToken cancellationToken);
}
