// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Retention;

/// <summary>
/// The conversation retention area: the owner's setting, kept by the house. Off by default; a linked app never switches it on.
/// </summary>
public sealed class KcConversationRetentionOptions
{
    public const string EnabledOutsideCallbackMessage =
        "CogiArtCommonOptions.ConversationRetention.Enabled must be set in the AddCogiArtCommon callback.";

    public const string NotEnabledMessage =
        "The conversation retention area is off: set options.ConversationRetention.Enabled = true in the AddCogiArtCommon callback.";

    public const string FollowingMessage =
        "ConversationRetention.Enabled and AddCogiArtCommonKeptConversationRetention exclude each other: an app that follows a house is not one.";

    public const string LinkedMessage =
        "A linked app takes the conversation retention from its source: switch ConversationRetention.Enabled off.";

    public bool Enabled { get; set; }
}
