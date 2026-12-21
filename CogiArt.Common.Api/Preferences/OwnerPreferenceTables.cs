// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Preferences;

/// <summary>
/// The table and the rules the database keeps on <c>owner_preference</c>: the theme is one of <see cref="UiThemes.All"/> and the UI
/// language one of <see cref="UiLanguages.All"/>, each or both may still be missing.
/// </summary>
public static class OwnerPreferenceTables
{
    public const string Table = "owner_preference";
    public const string ThemeName = "ck_owner_preference_theme";
    public const string UiLanguageName = "ck_owner_preference_ui_language";

    public static string Theme { get; } = $"theme IS NULL OR theme IN ({Quoted(UiThemes.All)})";

    public static string UiLanguage { get; } = $"ui_language IS NULL OR ui_language IN ({Quoted(UiLanguages.All)})";

    private static string Quoted(IEnumerable<string> values) => string.Join(", ", values.Select(value => $"'{value}'"));
}
