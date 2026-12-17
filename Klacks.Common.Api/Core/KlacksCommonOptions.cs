// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Common.Api.Preferences;

namespace Klacks.Common.Api.Core;

/// <summary>
/// The settings an including app gives the library.
/// </summary>
/// <param name="SupportedUiLanguages">The UI languages the app ships texts for; the server refuses any other. Default: all of <see cref="UiLanguages.All"/></param>
public sealed class KlacksCommonOptions
{
    public IReadOnlyList<string> SupportedUiLanguages { get; set; } = UiLanguages.All;
}
