// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.SignIn.Linked;

/// <summary>The stored state of <see cref="SignInOwnSignOutState"/>.</summary>
public interface ISignInOwnSignOutRepository
{
    Task<SignInOwnSignOutState?> ReadAsync();

    /// <summary>Stores the state of a link, in place of any other.</summary>
    Task StartAsync(Guid linkId, DateTime appliedUtc);

    /// <returns>False when the state is no longer at <paramref name="expectedAppliedUtc"/></returns>
    Task<bool> TryMoveAsync(Guid linkId, DateTime expectedAppliedUtc, DateTime appliedUtc, DateTime? ownEndedUtc);
}
