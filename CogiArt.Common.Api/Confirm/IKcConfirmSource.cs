// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Confirm;

/// <summary>
/// What an app lets its owner confirm on <see cref="KcConfirmRoutes.Page"/>. An app registers one, scoped; it tells several sorts of
/// things apart by the reference.
/// </summary>
public interface IKcConfirmSource
{
    /// <param name="reference">The reference in the address: 1 to 128 letters, digits, hyphens and underscores</param>
    /// <param name="cancellationToken">Cancels the read</param>
    /// <returns>What the owner is shown; null when it is unknown, settled or no longer open</returns>
    Task<KcConfirmation?> FindAsync(string reference, CancellationToken cancellationToken);

    /// <summary>
    /// Does what was shown, once. The app compares <see cref="KcConfirmation.Version"/> in the same transaction as its change and changes
    /// nothing when it no longer fits.
    /// </summary>
    /// <param name="reference">The reference in the address</param>
    /// <param name="shown">What the owner was shown</param>
    /// <param name="cancellationToken">Cancels the change</param>
    Task<KcConfirmResult> ConfirmAsync(string reference, KcConfirmation shown, CancellationToken cancellationToken);
}
