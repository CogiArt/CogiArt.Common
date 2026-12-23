// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Profile;

/// <summary>The owner's stored name and picture.</summary>
public interface IOwnerProfileStore
{
    /// <summary>Null while nothing was stored.</summary>
    Task<OwnerProfile?> FindAsync(CancellationToken cancellationToken);

    Task SaveNameAsync(string name, CancellationToken cancellationToken);

    /// <param name="picture">A picture that passed the rules; null removes it</param>
    Task SavePictureAsync(byte[]? picture, CancellationToken cancellationToken);
}
