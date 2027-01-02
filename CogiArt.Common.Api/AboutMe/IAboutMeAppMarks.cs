// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AboutMe;

/// <summary>
/// The marks of the connections. Only the source's own ways of making a connection write one; nothing a linked app sends reaches it.
/// </summary>
public interface IAboutMeAppMarks
{
    Task AddAsync(Guid linkId, string appKind, CancellationToken cancellationToken);

    /// <returns>Null for a connection without a mark</returns>
    Task<string?> ReadAsync(Guid linkId, CancellationToken cancellationToken);

    Task<IReadOnlyDictionary<Guid, string>> ReadAllAsync(CancellationToken cancellationToken);

    /// <returns>The apps a connection in use is marked for</returns>
    Task<IReadOnlyList<string>> ReadActiveKindsAsync(CancellationToken cancellationToken);

    /// <returns>The app and the stored rights of every connection in use that is marked for one</returns>
    Task<IReadOnlyList<(string AppKind, string Rights)>> ReadRightsAsync(CancellationToken cancellationToken);

    /// <summary>Called when a connection ends, so nothing of it stays.</summary>
    Task RemoveAsync(Guid linkId, CancellationToken cancellationToken);

    Task RemoveAllAsync(CancellationToken cancellationToken);
}
