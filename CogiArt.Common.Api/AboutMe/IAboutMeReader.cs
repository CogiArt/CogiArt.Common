// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AboutMe;

/// <summary>
/// A linked app's way to the details at its house: only the fields the app registered. Without a house, or when the house does not
/// answer or does not know these sections, the details are empty.
/// </summary>
public interface IAboutMeReader
{
    /// <param name="fresh">Asks the house even when the memory still holds an answer</param>
    /// <param name="cancellationToken">Cancels</param>
    Task<AboutMeDetails> ReadAsync(bool fresh, CancellationToken cancellationToken);
}
