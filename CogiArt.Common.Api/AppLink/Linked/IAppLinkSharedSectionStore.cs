// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.Linked;

/// <summary>Self-committing access to the shared sections a linked app holds.</summary>
public interface IAppLinkSharedSectionStore
{
    /// <returns>The rows without their content</returns>
    Task<IReadOnlyList<AppLinkSharedSection>> ListAsync(CancellationToken cancellationToken);

    /// <summary>Stores the row in place of the one of the same section.</summary>
    Task SaveAsync(AppLinkSharedSection section, CancellationToken cancellationToken);

    Task RemoveAsync(string section, CancellationToken cancellationToken);

    /// <summary>Removes every section of the source; those of <see cref="AppLinkLocalSections"/> stay.</summary>
    Task ClearAsync(CancellationToken cancellationToken);

    /// <returns>The content of a section of <see cref="AppLinkLocalSections"/>, with or without a source; null when there is none</returns>
    Task<byte[]?> ReadLocalAsync(string section, CancellationToken cancellationToken);
}
