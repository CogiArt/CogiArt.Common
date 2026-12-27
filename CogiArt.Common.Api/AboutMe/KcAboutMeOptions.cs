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

    /// <summary>
    /// Which linked app gets which field, by the name it connected with. The one list behind both what is handed out and what the
    /// owner's page says at each field; a link with a name that is not listed gets nothing.
    /// </summary>
    public IReadOnlyList<KcAboutMeRecipient> Recipients { get; set; } = [];

    public bool Receives(string linkName, AboutMeField field) =>
        Recipients.Any(recipient => recipient.Is(linkName) && recipient.Fields.Contains(field));

    public IReadOnlyList<string> NamesFor(AboutMeField field) =>
        Recipients.Where(recipient => recipient.Fields.Contains(field)).Select(recipient => recipient.Name).ToList();
}
