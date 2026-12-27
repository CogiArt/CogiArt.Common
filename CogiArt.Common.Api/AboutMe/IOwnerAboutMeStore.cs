// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AboutMe;

/// <summary>The owner's details in the app's database.</summary>
public interface IOwnerAboutMeStore : IOwnerAboutMeReader
{
    Task<AboutMeDetails> ReadAllAsync(CancellationToken cancellationToken);

    /// <summary>Keeps a value that passed <see cref="AboutMeRules.Clean"/>; an empty one deletes the field.</summary>
    Task SaveAsync(AboutMeField field, string value, CancellationToken cancellationToken);

    /// <returns>When a detail was last kept or deleted; null when never</returns>
    Task<DateTime?> ReadChangedUtcAsync(CancellationToken cancellationToken);

    Task DeleteAllAsync(CancellationToken cancellationToken);
}
