// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AboutMe;

/// <summary>What a source hands to its linked apps.</summary>
public interface IOwnerAboutMeReader
{
    /// <returns>The values of the kind, empty when there are none</returns>
    Task<IReadOnlyList<string>> ReadAsync(AboutMeKind kind, CancellationToken cancellationToken);
}
