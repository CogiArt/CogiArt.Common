// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;

namespace CogiArt.Common.Api.Preferences;

/// <summary>
/// The display preferences of one owner in <c>owner_preference</c>, keyed by the owner's row. A null value means "not stored yet": the
/// web UI then sends the value it shows. <see cref="Theme"/> is one of <see cref="UiThemes.All"/>, <see cref="UiLanguage"/> one of
/// <see cref="UiLanguages.All"/>.
/// </summary>
public class OwnerPreference
{
    public int OwnerId { get; set; }

    [MaxLength(PreferenceFieldLimits.UiThemeLength)]
    public string? Theme { get; set; }

    [MaxLength(PreferenceFieldLimits.UiLanguageLength)]
    public string? UiLanguage { get; set; }

    public DateTime UpdatedUtc { get; set; }
}
