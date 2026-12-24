// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.SignIn.Linked;

/// <summary>The stored state of <see cref="SignInOwnSignOutState"/>.</summary>
public interface ISignInOwnSignOutRepository
{
    Task<SignInOwnSignOutState?> ReadAsync();

    /// <summary>Stores the state of a link, in place of any other. A notice of changed credentials the app has not taken yet stays.</summary>
    Task StartAsync(Guid linkId, DateTime appliedUtc);

    /// <returns>False when the state is no longer at <paramref name="expectedAppliedUtc"/></returns>
    Task<bool> TryMoveAsync(DateTime expectedAppliedUtc, SignInOwnSignOutState next);

    /// <summary>Stores the number of the owner's credentials and, in the same write, the open notice of its change.</summary>
    /// <param name="linkId">The link the number came over</param>
    /// <param name="expected">The number it replaces; null for the first one</param>
    /// <param name="version">The new number</param>
    /// <param name="notice">Null when nothing is to be told</param>
    /// <returns>False when the row names another link or another number meanwhile</returns>
    Task<bool> TryFollowCredentialsAsync(Guid linkId, long? expected, long version, SignInHouseChange? notice);

    /// <summary>Notes that the source does not answer, unless that is noted already.</summary>
    Task MarkSilentAsync(Guid linkId, string houseName, DateTime sinceUtc);

    /// <summary>The app has taken the notice with this id.</summary>
    Task ChangeToldAsync(Guid noticeId);

    /// <summary>The app has taken the notice with this id.</summary>
    Task SilenceToldAsync(Guid noticeId);

    /// <summary>The app has taken the notice with this id: the silence is over.</summary>
    Task BackToldAsync(Guid noticeId);
}
