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
    /// Which app gets which kind. The one list behind both what is handed out and what the owner's page says at each kind. An app is
    /// told by the mark the source noted when the connection was made, never by a name the app states. The form of address goes to
    /// every connection that has the right of the profile; everything else only to a marked one.
    /// </summary>
    public IReadOnlyList<KcAboutMeRecipient> Recipients { get; set; } = [];

    public static bool GoesToEveryApp(AboutMeKind kind) => kind == AboutMeKind.AddressForm;

    public bool Receives(string? appKind, AboutMeKind kind) =>
        GoesToEveryApp(kind)
        || Recipients.Any(recipient => recipient.AppKind == appKind && recipient.Kinds.Contains(kind));

    public IReadOnlyList<string> NamesFor(AboutMeKind kind) =>
        Recipients.Where(recipient => recipient.Kinds.Contains(kind)).Select(recipient => recipient.Name).ToList();

    /// <returns>The app a pairing command with this name is for; null when it names none of the list</returns>
    public string? AppKindOfPairing(string commandName) =>
        Recipients.FirstOrDefault(recipient => recipient.IsPairedAs(commandName))?.AppKind;

    /// <returns>The name shown for a mark; the mark itself when no app of the list has it</returns>
    public string? AppNameOf(string? appKind) =>
        appKind is null ? null : Recipients.FirstOrDefault(recipient => recipient.AppKind == appKind)?.Name ?? appKind;

    public IReadOnlyList<AboutMeAppChoice> AppChoices =>
        Recipients.Select(recipient => new AboutMeAppChoice(recipient.AppKind, recipient.Name)).ToList();
}
