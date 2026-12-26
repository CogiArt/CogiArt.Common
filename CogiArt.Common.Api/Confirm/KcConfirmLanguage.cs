// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using Microsoft.Extensions.Options;

namespace CogiArt.Common.Api.Confirm;

/// <summary>
/// The UI language the confirmation page shows during this request, for the texts of an <see cref="IKcConfirmSource"/>; null when the
/// page named none the app supports.
/// </summary>
/// <param name="options">The languages the app supports</param>
public sealed class KcConfirmLanguage(IOptions<CogiArtCommonOptions> options)
{
    public string? Value { get; private set; }

    internal void Take(string? named) =>
        Value = options.Value.SupportedUiLanguages.FirstOrDefault(language => string.Equals(language, named, StringComparison.Ordinal));
}
