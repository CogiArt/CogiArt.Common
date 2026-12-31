// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink.Linked;
using CogiArt.Common.Api.AppLink.SignIn.Linked;
using CogiArt.Common.Api.AppLink.Source;
using CogiArt.Common.Api.Auth.Accounts;
using CogiArt.Common.Api.Auth.SignInLog;
using CogiArt.Common.Api.Auth.Sessions;
using CogiArt.Common.Api.Auth.Throttle;
using CogiArt.Common.Api.Llm.Settings;
using CogiArt.Common.Api.Llm.Sync;
using CogiArt.Common.Api.Llm.Tasks;
using CogiArt.Common.Api.Llm.Usage;
using CogiArt.Common.Api.AppLink.SignIn.Emergency;
using CogiArt.Common.Api.Mcp.Tokens;
using CogiArt.Common.Api.OwnerNotices;
using CogiArt.Common.Api.Auth.Passkeys;
using CogiArt.Common.Api.Speech.Glossary;
using CogiArt.Common.Api.Speech.Settings;
using CogiArt.Common.Api.AboutMe;
using CogiArt.Common.Api.Profile;
using CogiArt.Common.Api.Retention;
using Microsoft.EntityFrameworkCore.Metadata;
using CogiArt.Common.Api.Devices.Store;
using CogiArt.Common.Api.McpClient.Store;

namespace CogiArt.Common.Api.Core;

/// <summary>
/// Compares the app's EF model with the area switches: with speech on the model must hold all speech tables, with speech off none of
/// them; the same for the LLM, the MCP, the Auth, the Devices and the McpClient area. Only the model is read, never the database. Each mismatch gives a message that names the switch
/// and the fix (<see cref="CogiArtCommonModelBuilderExtensions.ApplyCogiArtCommonConfigurations"/> with the matching
/// <see cref="CogiArtCommonAreas"/>, or the switch in the <c>AddCogiArtCommon</c> callback).
/// </summary>
public static class CogiArtCommonModelCheck
{
    public const string SpeechWithoutTablesMessage =
        "The speech area is on (CogiArtCommonOptions.Speech.Enabled = true) but the app's model has no speech tables: call " +
        "ApplyCogiArtCommonConfigurations without CogiArtCommonAreas.WithoutSpeech, or switch speech off with " +
        "options.Speech.Enabled = false in the AddCogiArtCommon callback.";

    public const string SpeechTablesWithoutAreaMessage =
        "The speech area is off (CogiArtCommonOptions.Speech.Enabled = false) but the app's model has the speech tables: pass " +
        "CogiArtCommonAreas.WithoutSpeech to ApplyCogiArtCommonConfigurations, or leave speech on.";

    public const string LlmWithoutTablesMessage =
        "The LLM area is on (CogiArtCommonOptions.Llm.Enabled = true) but the app's model has no LLM tables: pass " +
        "CogiArtCommonAreas.Llm to ApplyCogiArtCommonConfigurations, or leave the LLM area off.";

    public const string LlmTablesWithoutAreaMessage =
        "The LLM area is off (CogiArtCommonOptions.Llm.Enabled = false) but the app's model has the LLM tables: call " +
        "ApplyCogiArtCommonConfigurations without CogiArtCommonAreas.Llm, or switch the LLM area on with options.Llm.Enabled = true " +
        "in the AddCogiArtCommon callback.";

    public const string LlmDailyUsageWithoutTableMessage =
        "The daily count of model calls is on (CogiArtCommonOptions.Llm.CountDailyUsage = true) but the app's model has no table for " +
        "it: pass CogiArtCommonAreas.LlmDailyUsage to ApplyCogiArtCommonConfigurations and add a migration, or leave the count off.";

    public const string LlmDailyUsageTableWithoutCountMessage =
        "The daily count of model calls is off (CogiArtCommonOptions.Llm.CountDailyUsage = false) but the app's model has its table: " +
        "call ApplyCogiArtCommonConfigurations without CogiArtCommonAreas.LlmDailyUsage, or switch the count on in the " +
        "AddCogiArtCommon callback.";

    public const string McpWithoutTablesMessage =
        "The MCP area is on (CogiArtCommonOptions.Mcp.Enabled = true) but the app's model has no MCP token table: pass " +
        "CogiArtCommonAreas.Mcp to ApplyCogiArtCommonConfigurations, or leave the MCP area off.";

    public const string McpTablesWithoutAreaMessage =
        "The MCP area is off (CogiArtCommonOptions.Mcp.Enabled = false) but the app's model has the MCP token table: call " +
        "ApplyCogiArtCommonConfigurations without CogiArtCommonAreas.Mcp, or switch the MCP area on with options.Mcp.Enabled = true " +
        "in the AddCogiArtCommon callback.";

    public const string AuthWithoutTablesMessage =
        "The Auth area is on (CogiArtCommonOptions.Auth.Enabled = true) but the app's model has no Auth tables: pass " +
        "CogiArtCommonAreas.Auth to ApplyCogiArtCommonConfigurations, or leave the Auth area off.";

    public const string AuthTablesWithoutAreaMessage =
        "The Auth area is off (CogiArtCommonOptions.Auth.Enabled = false) but the app's model has the Auth tables: call " +
        "ApplyCogiArtCommonConfigurations without CogiArtCommonAreas.Auth, or switch the Auth area on with options.Auth.Enabled = true " +
        "in the AddCogiArtCommon callback.";

    public const string DevicesWithoutTablesMessage =
        "The Devices area is on (CogiArtCommonOptions.Devices.Enabled = true) but the app's model has no Devices tables: pass " +
        "CogiArtCommonAreas.Devices to ApplyCogiArtCommonConfigurations, or leave the Devices area off.";

    public const string DevicesTablesWithoutAreaMessage =
        "The Devices area is off (CogiArtCommonOptions.Devices.Enabled = false) but the app's model has the Devices tables: call " +
        "ApplyCogiArtCommonConfigurations without CogiArtCommonAreas.Devices, or switch the Devices area on with options.Devices.Enabled = true " +
        "in the AddCogiArtCommon callback.";

    public const string McpClientWithoutTablesMessage =
        "The McpClient area is on (CogiArtCommonOptions.McpClient.Enabled = true) but the app's model has no McpClient tables: pass " +
        "CogiArtCommonAreas.McpClient to ApplyCogiArtCommonConfigurations, or leave the McpClient area off.";

    public const string McpClientTablesWithoutAreaMessage =
        "The McpClient area is off (CogiArtCommonOptions.McpClient.Enabled = false) but the app's model has the McpClient tables: call " +
        "ApplyCogiArtCommonConfigurations without CogiArtCommonAreas.McpClient, or switch the McpClient area on with options.McpClient.Enabled = true " +
        "in the AddCogiArtCommon callback.";

    public const string SignInOnlyWithoutTablesMessage =
        "The sign-in-only side is on (CogiArtCommonOptions.AppLink.SignInOnlyEnabled = true) but the app's model lacks its tables: " +
        "pass CogiArtCommonAreas.SignInOnly to ApplyCogiArtCommonConfigurations, or leave it off.";

    public const string SignInOnlyTablesWithoutAreaMessage =
        "The sign-in-only side is off (CogiArtCommonOptions.AppLink.SignInOnlyEnabled = false) but the app's model has its tables: " +
        "call ApplyCogiArtCommonConfigurations without CogiArtCommonAreas.SignInOnly, or switch it on in the AddCogiArtCommon callback.";

    public const string AppLinkSourceWithoutTablesMessage =
        "The AppLink source is on (CogiArtCommonOptions.AppLink.SourceEnabled = true) but the app's model has no table of connected apps: " +
        "pass CogiArtCommonAreas.AppLinkSource to ApplyCogiArtCommonConfigurations, or leave the source off.";

    public const string AppLinkSourceTablesWithoutAreaMessage =
        "The AppLink source is off (CogiArtCommonOptions.AppLink.SourceEnabled = false) but the app's model has the table of connected apps: " +
        "call ApplyCogiArtCommonConfigurations without CogiArtCommonAreas.AppLinkSource, or switch the source on in the AddCogiArtCommon callback.";

    public const string AppLinkLinkedWithoutTablesMessage =
        "The linked side of AppLink is on (CogiArtCommonOptions.AppLink.LinkedEnabled = true) but the app's model has no source table: " +
        "pass CogiArtCommonAreas.AppLinkLinked to ApplyCogiArtCommonConfigurations, or leave the linked side off.";

    public const string AppLinkLinkedTablesWithoutAreaMessage =
        "The linked side of AppLink is off (CogiArtCommonOptions.AppLink.LinkedEnabled = false) but the app's model has the source table: " +
        "call ApplyCogiArtCommonConfigurations without CogiArtCommonAreas.AppLinkLinked, or switch it on in the AddCogiArtCommon callback.";

    public const string AboutMeWithoutTablesMessage =
        "The about-me area is on (CogiArtCommonOptions.AboutMe.Enabled = true) but the app's model has no about-me table: pass " +
        "CogiArtCommonAreas.AboutMe to ApplyCogiArtCommonConfigurations, or leave the about-me area off.";

    public const string AboutMeTablesWithoutAreaMessage =
        "The about-me area is off (CogiArtCommonOptions.AboutMe.Enabled = false) but the app's model has the about-me table: call " +
        "ApplyCogiArtCommonConfigurations without CogiArtCommonAreas.AboutMe, or switch it on in the AddCogiArtCommon callback.";

    public const string ConversationRetentionWithoutTablesMessage =
        "The conversation retention area is on (CogiArtCommonOptions.ConversationRetention.Enabled = true) but the app's model has no " +
        "table for it: pass CogiArtCommonAreas.ConversationRetention to ApplyCogiArtCommonConfigurations, or leave the area off.";

    public const string ConversationRetentionTablesWithoutAreaMessage =
        "The conversation retention area is off (CogiArtCommonOptions.ConversationRetention.Enabled = false) but the app's model has " +
        "its table: call ApplyCogiArtCommonConfigurations without CogiArtCommonAreas.ConversationRetention, or switch it on in the " +
        "AddCogiArtCommon callback.";

    public const string ProfileWithoutTablesMessage =
        "The profile area is on (CogiArtCommonOptions.Profile.Enabled = true) but the app's model has no profile table: pass " +
        "CogiArtCommonAreas.Profile to ApplyCogiArtCommonConfigurations, or leave the profile area off.";

    public const string ProfileTablesWithoutAreaMessage =
        "The profile area is off (CogiArtCommonOptions.Profile.Enabled = false) but the app's model has the profile table: call " +
        "ApplyCogiArtCommonConfigurations without CogiArtCommonAreas.Profile, or switch it on in the AddCogiArtCommon callback.";

    public const string OwnerNoticesWithoutTablesMessage =
        "The owner notices are on (CogiArtCommonOptions.OwnerNotices.Enabled = true) but the app's model has no table for them: pass " +
        "CogiArtCommonAreas.OwnerNotices to ApplyCogiArtCommonConfigurations, or leave them off.";

    public const string OwnerNoticesTablesWithoutAreaMessage =
        "The owner notices are off (CogiArtCommonOptions.OwnerNotices.Enabled = false) but the app's model has the table for them: call " +
        "ApplyCogiArtCommonConfigurations without CogiArtCommonAreas.OwnerNotices, or switch them on in the AddCogiArtCommon callback.";

    public const string PasskeysWithoutTableMessage =
        "Passkeys are on (CogiArtCommonOptions.Auth.PasskeyOrigin is set) but the app's model has no table for them: pass " +
        "CogiArtCommonAreas.Passkeys to ApplyCogiArtCommonConfigurations, or leave the origin empty.";

    private static readonly Type[] OwnerNoticesEntities = [typeof(OwnerNotice)];

    private static readonly Type[] ProfileEntities = [typeof(OwnerProfile)];
    private static readonly Type[] AboutMeEntities = [typeof(OwnerAboutMe), typeof(AboutMeAppMark)];

    private static readonly Type[] ConversationRetentionEntities = [typeof(OwnerConversationRetention)];

    private static readonly Type[] AppLinkLinkedEntities = [typeof(AppLinkSource)];
    private static readonly Type[] SignInOnlyEntities = [typeof(AppLinkSource), typeof(SignInDerivedSession), typeof(SignInOwnSignOutState), typeof(EmergencyLink)];

    private static readonly Type[] AppLinkSourceEntities = [typeof(AppLinkClient)];

    private static readonly Type[] McpClientEntities =
        [typeof(McpClientConnection), typeof(McpClientTool), typeof(McpClientCall), typeof(McpClientAuditKey)];

    private static readonly Type[] DevicesEntities = [typeof(PairedDevice), typeof(DeviceEvent), typeof(DeviceAuditKey)];

    private static readonly Type[] LlmDailyUsageEntities = [typeof(LlmDailyUsage)];

    private static readonly Type[] McpEntities = [typeof(McpAccessToken)];

    private static readonly Type[] AuthEntities =
        [typeof(OwnerAccount), typeof(OwnerSession), typeof(OwnerRecoveryCode), typeof(AuthThrottleEntry), typeof(SignInEvent)];

    private static readonly Type[] SpeechEntities = [typeof(SpeechSetting), typeof(SpeechGlossaryEntry)];

    private static readonly Type[] LlmEntities =
        [typeof(LlmProviderSetting), typeof(LlmModelSetting), typeof(LlmModelSyncLog), typeof(LlmTaskModel)];

    /// <param name="model">The app's model</param>
    /// <param name="speechEnabled">The speech switch</param>
    /// <param name="llmEnabled">The LLM switch</param>
    /// <param name="mcpEnabled">The MCP switch</param>
    /// <param name="authEnabled">The Auth switch</param>
    /// <param name="devicesEnabled">The Devices switch</param>
    /// <param name="mcpClientEnabled">The McpClient switch</param>
    /// <param name="appLinkSourceEnabled">The AppLink source switch</param>
    /// <param name="appLinkLinkedEnabled">The switch of the linked side of AppLink</param>
    /// <param name="signInOnlyEnabled">The switch of the sign-in-only side</param>
    /// <param name="ownerNoticesEnabled">The switch of the owner notices</param>
    /// <param name="llmDailyUsageEnabled">True when the daily count of model calls is on</param>
    /// <param name="passkeysEnabled">True when the origin of the passkeys is set; the table alone, with the origin empty, is no mismatch</param>
    /// <returns>The messages of all mismatches; empty when model and switches agree</returns>
    public static IReadOnlyList<string> Mismatches(
        IModel model, bool speechEnabled, bool llmEnabled, bool mcpEnabled = false, bool authEnabled = false, bool devicesEnabled = false,
        bool mcpClientEnabled = false, bool appLinkSourceEnabled = false, bool appLinkLinkedEnabled = false,
        bool profileEnabled = false, bool signInOnlyEnabled = false, bool ownerNoticesEnabled = false,
        bool passkeysEnabled = false, bool aboutMeEnabled = false, bool conversationRetentionEnabled = false,
        bool llmDailyUsageEnabled = false)
    {
        var mismatches = new List<string>();
        AddMismatch(mismatches, model, SpeechEntities, speechEnabled, SpeechWithoutTablesMessage, SpeechTablesWithoutAreaMessage);
        AddMismatch(mismatches, model, LlmEntities, llmEnabled, LlmWithoutTablesMessage, LlmTablesWithoutAreaMessage);
        AddMismatch(
            mismatches, model, LlmDailyUsageEntities, llmDailyUsageEnabled, LlmDailyUsageWithoutTableMessage, LlmDailyUsageTableWithoutCountMessage);
        AddMismatch(mismatches, model, McpEntities, mcpEnabled, McpWithoutTablesMessage, McpTablesWithoutAreaMessage);
        AddMismatch(mismatches, model, AuthEntities, authEnabled, AuthWithoutTablesMessage, AuthTablesWithoutAreaMessage);
        AddMismatch(mismatches, model, DevicesEntities, devicesEnabled, DevicesWithoutTablesMessage, DevicesTablesWithoutAreaMessage);
        AddMismatch(mismatches, model, McpClientEntities, mcpClientEnabled, McpClientWithoutTablesMessage, McpClientTablesWithoutAreaMessage);
        AddMismatch(
            mismatches, model, AppLinkSourceEntities, appLinkSourceEnabled, AppLinkSourceWithoutTablesMessage, AppLinkSourceTablesWithoutAreaMessage);
        if (!signInOnlyEnabled)
        {
            AddMismatch(
                mismatches, model, AppLinkLinkedEntities, appLinkLinkedEnabled, AppLinkLinkedWithoutTablesMessage, AppLinkLinkedTablesWithoutAreaMessage);
        }

        if (signInOnlyEnabled && !SignInOnlyEntities.All(entity => model.FindEntityType(entity) is not null))
        {
            mismatches.Add(SignInOnlyWithoutTablesMessage);
        }
        else if (!signInOnlyEnabled && model.FindEntityType(typeof(SignInOwnSignOutState)) is not null)
        {
            mismatches.Add(SignInOnlyTablesWithoutAreaMessage);
        }

        AddMismatch(mismatches, model, ProfileEntities, profileEnabled, ProfileWithoutTablesMessage, ProfileTablesWithoutAreaMessage);
        AddMismatch(mismatches, model, AboutMeEntities, aboutMeEnabled, AboutMeWithoutTablesMessage, AboutMeTablesWithoutAreaMessage);
        AddMismatch(
            mismatches, model, ConversationRetentionEntities, conversationRetentionEnabled, ConversationRetentionWithoutTablesMessage,
            ConversationRetentionTablesWithoutAreaMessage);
        AddMismatch(
            mismatches, model, OwnerNoticesEntities, ownerNoticesEnabled, OwnerNoticesWithoutTablesMessage, OwnerNoticesTablesWithoutAreaMessage);
        if (passkeysEnabled && model.FindEntityType(typeof(OwnerPasskey)) is null)
        {
            mismatches.Add(PasskeysWithoutTableMessage);
        }

        return mismatches;
    }

    private static void AddMismatch(
        List<string> mismatches, IModel model, Type[] entities, bool enabled, string missingMessage, string unexpectedMessage)
    {
        if (enabled && !entities.All(entity => model.FindEntityType(entity) is not null))
        {
            mismatches.Add(missingMessage);
        }
        else if (!enabled && entities.Any(entity => model.FindEntityType(entity) is not null))
        {
            mismatches.Add(unexpectedMessage);
        }
    }
}
