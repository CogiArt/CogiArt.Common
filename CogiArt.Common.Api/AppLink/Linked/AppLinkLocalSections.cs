// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.Linked;

/// <summary>Rows of the section store that this app writes itself: no source sends them and a disconnect keeps them.</summary>
public static class AppLinkLocalSections
{
    public const string SpeechCloudConsent = "speech-cloud-consent";
    public const string LlmHostRest = "llm-host-rest";
    public const string ConversationRetention = "conversation-retention-kept";

    internal static readonly string[] All = [SpeechCloudConsent, LlmHostRest, ConversationRetention];
}
