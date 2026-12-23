// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.Sections;

/// <summary>
/// The source app's port over the owner's name and picture. Optional: a source without it offers no profile section. The picture
/// travels only when it passes <see cref="SharedPictureRules"/>.
/// </summary>
public interface ISharedProfileReader
{
    /// <summary>The owner's profile. A read that cannot be completed must throw.</summary>
    Task<SharedProfile> ReadAsync(CancellationToken cancellationToken);
}
