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
}
