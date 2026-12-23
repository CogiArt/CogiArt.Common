// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.SignIn.Source;

/// <summary>Reads and writes the section list of one connected app, for the sign-in entry.</summary>
public interface ISignInRightRepository
{
    /// <returns>The stored list; null for an unknown or revoked link</returns>
    Task<string?> FindSectionsAsync(Guid linkId, CancellationToken cancellationToken);

    /// <returns>False when the list is no longer <paramref name="expected"/></returns>
    Task<bool> TryReplaceSectionsAsync(Guid linkId, string expected, string sections, CancellationToken cancellationToken);
}
