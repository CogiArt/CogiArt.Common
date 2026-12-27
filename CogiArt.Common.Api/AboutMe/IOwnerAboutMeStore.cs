// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AboutMe;

/// <summary>The owner's facts in the app's database.</summary>
public interface IOwnerAboutMeStore : IOwnerAboutMeReader
{
    /// <returns>The rows of the kinds this version knows, in a steady order</returns>
    Task<IReadOnlyList<OwnerAboutMe>> ReadRowsAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Keeps a value that passed <see cref="AboutMeRules.Clean"/>. A kind with one value is replaced, an empty value deletes it.
    /// A kind with several values gets a new row without an id; with one, that row is changed or, for an empty value, deleted.
    /// </summary>
    /// <returns>False when the id names no row of the kind or the kind is full</returns>
    Task<bool> SaveAsync(AboutMeKind kind, string? id, string value, string label, CancellationToken cancellationToken);

    /// <returns>When a fact was last kept or deleted; null when never</returns>
    Task<DateTime?> ReadChangedUtcAsync(CancellationToken cancellationToken);

    Task DeleteAllAsync(CancellationToken cancellationToken);
}
