// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Profile;

/// <summary>
/// The profile area: the owner's name and picture, kept by the app that hands them to linked apps. Off by default.
/// </summary>
public sealed class KcProfileOptions
{
    public const string EnabledOutsideCallbackMessage =
        "CogiArtCommonOptions.Profile.Enabled must be set in the AddCogiArtCommon callback.";

    public const string NotEnabledMessage =
        "The profile area is off: set options.Profile.Enabled = true in the AddCogiArtCommon callback.";

    public bool Enabled { get; set; }
}
