// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink;

/// <summary>
/// The source app's port over the owner's profile picture. Optional: a source without it shares no picture and its link codes do not
/// grant the section. What it hands over travels only when it passes <see cref="SharedPictureRules"/>.
/// </summary>
public interface ISharedProfilePictureReader
{
    /// <summary>The picture's bytes, or null when the owner has none. A read that cannot be completed must throw.</summary>
    Task<byte[]?> ReadAsync(CancellationToken cancellationToken);
}
