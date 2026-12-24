// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core.Notices;

namespace CogiArt.Common.Api.AppLink.SignIn.Linked;

/// <summary>The stored state of <see cref="SignInOwnSignOutState"/>.</summary>
public interface ISignInOwnSignOutRepository
{
    Task<SignInOwnSignOutState?> ReadAsync();

    /// <summary>Stores the state of a link, in place of any other. The open notices of changed credentials and of an ended link stay.</summary>
    Task StartAsync(Guid linkId, DateTime appliedUtc);

    /// <returns>False when the state is no longer at <paramref name="expectedAppliedUtc"/></returns>
    Task<bool> TryMoveAsync(DateTime expectedAppliedUtc, SignInOwnSignOutState next);

    /// <summary>Stores the number of the owner's credentials and, in the same write, the open notice of its change.</summary>
    /// <param name="linkId">The link the number came over</param>
    /// <param name="expected">The number it replaces; null for the first one</param>
    /// <param name="version">The new number</param>
    /// <param name="notice">Null when nothing is to be told</param>
    /// <returns>False when the row names another link or another number meanwhile</returns>
    Task<bool> TryFollowCredentialsAsync(Guid linkId, long? expected, long version, SignInHouseNotice? notice);

    /// <summary>
    /// Notes that the source is silent and why, unless that is noted already. "No longer names the credentials" takes the place of
    /// "cannot be reached", never the other way round.
    /// </summary>
    Task MarkSilentAsync(Guid linkId, string houseName, OwnerSecurityNoticeKind kind, DateTime sinceUtc);

    /// <summary>The notice of changed credentials with this id is handed over for the first time now.</summary>
    /// <returns>False when another change took its place meanwhile</returns>
    Task<bool> ChangeTriedAsync(Guid noticeId, DateTime triedUtc);

    /// <summary>The app has taken the notice with this id.</summary>
    Task ChangeToldAsync(Guid noticeId);

    /// <summary>The app has taken the notice with this id.</summary>
    Task EndToldAsync(Guid noticeId);

    /// <summary>The app has taken the notice with this id.</summary>
    Task SilenceToldAsync(Guid noticeId);

    /// <summary>The app has taken the notice with this id: the silence is over.</summary>
    Task BackToldAsync(Guid noticeId);
}
