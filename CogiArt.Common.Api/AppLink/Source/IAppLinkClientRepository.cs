// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.Source;

/// <summary>Stores the connected apps. Every call commits at once.</summary>
public interface IAppLinkClientRepository
{
    /// <summary>Removes the earlier waiting codes and adds the new one, in one transaction.</summary>
    Task ReplaceWaitingAsync(AppLinkClient client, CancellationToken cancellationToken);

    Task<AppLinkClient?> FindWaitingAsync(string codeHash, DateTime nowUtc, CancellationToken cancellationToken);

    /// <summary>
    /// Consumes a waiting code in one conditional statement: the row becomes active, the code and its secret are deleted. False when
    /// the code was used, expired or removed meanwhile.
    /// </summary>
    Task<bool> ActivateAsync(
        Guid id, string label, string tokenHash, string protectedLinkKey, DateTime nowUtc, CancellationToken cancellationToken);

    /// <summary>The active or revoked link of a token hash, untracked.</summary>
    Task<AppLinkClient?> FindByTokenHashAsync(string tokenHash, CancellationToken cancellationToken);

    Task<AppLinkClient?> FindAsync(Guid id, CancellationToken cancellationToken);

    Task<List<AppLinkClient>> ListAsync(CancellationToken cancellationToken);

    Task TouchAsync(Guid id, DateTime usedUtc, CancellationToken cancellationToken);

    /// <summary>Revokes an active link (also again) or removes a waiting code. False when there is no such row.</summary>
    /// <returns>False when the stored list is no longer the expected one or the link is revoked</returns>
    Task<bool> ReplaceSectionsAsync(Guid id, string expected, string next, CancellationToken cancellationToken);

    Task<bool> RevokeAsync(Guid id, DateTime revokedUtc, CancellationToken cancellationToken);

    /// <summary>Removes expired waiting codes and links revoked before <paramref name="revokedBeforeUtc"/>.</summary>
    Task PurgeAsync(DateTime nowUtc, DateTime revokedBeforeUtc, CancellationToken cancellationToken);

    /// <summary>Ends every link without loading a row: waiting codes are deleted, active links revoked.</summary>
    /// <returns>How many links were ended</returns>
    Task<int> RevokeAllAsync(DateTime revokedUtc, CancellationToken cancellationToken);
}
