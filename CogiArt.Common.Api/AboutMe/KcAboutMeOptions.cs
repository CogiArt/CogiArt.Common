// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AboutMe;

/// <summary>The about-me area: the owner's own details, kept by the app that hands them to linked apps. Off by default.</summary>
public sealed class KcAboutMeOptions
{
    public const string EnabledOutsideCallbackMessage =
        "CogiArtCommonOptions.AboutMe.Enabled must be set in the AddCogiArtCommon callback.";

    public const string NotEnabledMessage =
        "The about-me area is off: set options.AboutMe.Enabled = true in the AddCogiArtCommon callback.";

    public bool Enabled { get; set; }
}
