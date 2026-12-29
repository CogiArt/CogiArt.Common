// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Retention;

/// <summary>
/// Where an app that follows a house keeps the last valid value: one row of bytes the library reads and writes and nobody else
/// reads into. A linked app gets the library's own; an app that takes only the sign-in registers its own with
/// <see cref="ConversationRetentionServiceCollectionExtensions.AddCogiArtCommonKeptConversationRetention"/>. The row outlives
/// a disconnect.
/// </summary>
public interface IKeptConversationRetention
{
    /// <returns>Null only when nothing was ever kept. A read that cannot be completed must throw: null counts as 92 days.</returns>
    Task<byte[]?> ReadAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Reads and writes as one step under a lock, so that no other change falls between. A write that cannot be completed must throw.
    /// </summary>
    /// <param name="change">Gets what is kept, null when nothing is, and returns what to keep; null keeps it as it is</param>
    /// <param name="cancellationToken">Cancels</param>
    Task ChangeAsync(Func<byte[]?, byte[]?> change, CancellationToken cancellationToken);
}
