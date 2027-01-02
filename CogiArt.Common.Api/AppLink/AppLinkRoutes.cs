// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink;

/// <summary>
/// The routes of the AppLink area. An app with its own write guard (for example a required request header) exempts exactly
/// <see cref="Exchange"/> (POST, proved by the link code) and, on a source, <see cref="Link"/> (DELETE, proved by the link token):
/// neither call comes from a browser or carries a cookie.
/// </summary>
public static class AppLinkRoutes
{
    public const string Exchange = "api/app-link/exchange";
    public const string AiProvidersSection = "api/app-link/sections/ai-providers";
    public const string ProfileSection = "api/app-link/sections/profile";
    public const string SpeechSection = "api/app-link/sections/speech";
    public const string SpeechGlossarySection = "api/app-link/sections/speech-glossary";
    public const string ConversationRetentionSection = "api/app-link/sections/conversation-retention";

    /// <summary>The other apps a linked app can lead to; the sign-in right opens it, no section of its own.</summary>
    public const string AppsSection = "api/app-link/sections/apps";

    private const string SectionPrefix = "api/app-link/sections/";

    public static string SectionOf(string section) => SectionPrefix + section;
    public const string Link = "api/app-link/link";
    public const string Clients = "api/app-link/clients";
    public const string Client = "api/app-link/clients/{clientId:guid}";

    /// <summary>For the source's own pages: the connected apps the owner can open with the same sign-in.</summary>
    public const string ClientApps = "api/app-link/clients/apps";

    public const string ClientSharedSettings = "api/app-link/clients/{clientId:guid}/shared-settings";

    /// <summary>What an app gets only to replace it on the way to a cloud model: a right of its own, given by the owner at the link.</summary>
    public const string ClientMasking = "api/app-link/clients/{clientId:guid}/masking";
    public const string Codes = "api/app-link/codes";
    public const string Source = "api/app-link/source";
    public const string SourcePreview = "api/app-link/source/preview";
    public const string SourceApply = "api/app-link/source/apply";
    public const string SourceAdopt = "api/app-link/source/adopt";
    public const string SourceRefresh = "api/app-link/source/refresh";
    public const string SourceDefault = "api/app-link/source/default";
    public const string SourceConfirmHost = "api/app-link/source/confirm-host";
    public const string SourcePicture = "api/app-link/source/picture";

    public const string RequestNumberHeader = "X-Kc-Link-Request";
    public const string ContentTagHeader = "X-Kc-Link-Tag";
    public const string SameMachineHeader = "X-Kc-Link-Same-Machine";
}
