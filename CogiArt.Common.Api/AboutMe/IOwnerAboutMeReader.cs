// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AboutMe;

/// <summary>The source app's port over one detail. Without it a source offers no about-me section.</summary>
public interface IOwnerAboutMeReader
{
    /// <returns>Null when the field has no value. A read that cannot be completed must throw.</returns>
    Task<string?> ReadAsync(AboutMeField field, CancellationToken cancellationToken);
}
