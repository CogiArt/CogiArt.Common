// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Preferences;

/// <summary>
/// The field keys and texts of a refused display preference (a 400 validation problem).
/// </summary>
public static class OwnerPreferenceErrorTexts
{
    public const string ThemeKey = "Theme";
    public const string LanguageKey = "Language";

    public const string ThemeNotAllowed = "The field Theme is not a theme of the web UI.";
    public const string LanguageNotAllowed = "The field Language is not a language of the web UI.";
}
