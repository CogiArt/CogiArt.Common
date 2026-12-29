// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.Protocol;

/// <summary>
/// The fixed numbers and labels of the link protocol: ECDH P-256, HKDF-SHA256, AES-256-GCM and HMAC-SHA256. Every derived key has a
/// label of its own, so a key of one purpose never opens another.
/// </summary>
public static class AppLinkProtocol
{
    public const int Version = 1;
    public const int SecretBytes = 32;
    public const int RequestNumberBytes = 32;
    public const int KeyBytes = 32;
    public const int NonceBytes = 12;
    public const int TagBytes = 16;
    public const int ProofBytes = 32;

    public const string LinkKeyLabel = "cogiart/app-link/v1/link-key";
    public const string ExchangeProofLabel = "cogiart/app-link/v1/exchange-proof";
    public const string ExchangeAnswerLabel = "cogiart/app-link/v1/exchange-answer";
    public const string SectionLabel = "cogiart/app-link/v1/section";
    public const string ContentTagLabel = "cogiart/app-link/v1/content-tag";

    public const string AiProvidersSection = "ai-providers";
    public const string ProfileSection = "profile";
    public const string SpeechSection = "speech";
    public const string SpeechGlossarySection = "speech-glossary";

    /// <summary>No right of its own: the right to the AI providers, the base of every link, covers it.</summary>
    public const string ConversationRetentionSection = "conversation-retention";

    /// <summary>Only a label of the seal and the route: no link stores it, the sign-in right decides.</summary>
    public const string AppsSection = "apps";
}
