// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Preferences;

/// <summary>
/// The colour themes of the web UI, the one list the server accepts for the owner's stored theme. The web UI names the same eight in
/// <c>theme-mode.type.ts</c> of CogiArt.Common.Ui.
/// </summary>
public static class UiThemes
{
    public const string Light = "light";
    public const string Klacks = "klacks";
    public const string Dark = "dark";
    public const string HighContrast = "high-contrast";
    public const string Blue = "blue";
    public const string Warm = "warm";
    public const string Oled = "oled";
    public const string Dimmed = "dimmed";

    public static readonly IReadOnlyList<string> All = [Light, Klacks, Dark, HighContrast, Blue, Warm, Oled, Dimmed];

    public static bool IsAllowed(string? theme) => theme is not null && All.Contains(theme, StringComparer.Ordinal);
}
