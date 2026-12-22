// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink;

/// <summary>
/// The source app's port over its own provider tables. The app hands over everything it has, including switched-off providers; the
/// library decides what travels. A read that cannot be completed (for example a key that cannot be decrypted because of a transient
/// fault) must throw: a provider that is silently missing from the answer is switched off and loses its key in every linked app.
/// A key that is permanently unreadable may be left out as a provider without key.
/// </summary>
public interface ISharedAiProviderReader
{
    /// <summary>True while the app's provider settings are locked; no new link code is created then.</summary>
    Task<bool> IsLockedAsync(CancellationToken cancellationToken);

    Task<SharedAiProviderSet> ReadAsync(CancellationToken cancellationToken);
}
