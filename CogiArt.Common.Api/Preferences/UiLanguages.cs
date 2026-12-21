// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Preferences;

/// <summary>
/// All UI languages the library has texts for. The database accepts each of them; an app narrows the list it offers through
/// <see cref="Core.CogiArtCommonOptions.SupportedUiLanguages"/>.
/// </summary>
public static class UiLanguages
{
    public const string De = "de";
    public const string En = "en";
    public const string Fr = "fr";
    public const string It = "it";

    public static readonly IReadOnlyList<string> All = [De, En, Fr, It];
}
