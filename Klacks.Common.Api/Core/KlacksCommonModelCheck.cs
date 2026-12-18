// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Common.Api.Auth.Accounts;
using Klacks.Common.Api.Auth.SignInLog;
using Klacks.Common.Api.Auth.Sessions;
using Klacks.Common.Api.Auth.Throttle;
using Klacks.Common.Api.Llm.Settings;
using Klacks.Common.Api.Llm.Sync;
using Klacks.Common.Api.Llm.Tasks;
using Klacks.Common.Api.Mcp.Tokens;
using Klacks.Common.Api.Speech.Glossary;
using Klacks.Common.Api.Speech.Settings;
using Microsoft.EntityFrameworkCore.Metadata;
using Klacks.Common.Api.Devices.Store;
using Klacks.Common.Api.McpClient.Store;

namespace Klacks.Common.Api.Core;

/// <summary>
/// Compares the app's EF model with the area switches: with speech on the model must hold all speech tables, with speech off none of
/// them; the same for the LLM, the MCP, the Auth, the Devices and the McpClient area. Only the model is read, never the database. Each mismatch gives a message that names the switch
/// and the fix (<see cref="KlacksCommonModelBuilderExtensions.ApplyKlacksCommonConfigurations"/> with the matching
/// <see cref="KlacksCommonAreas"/>, or the switch in the <c>AddKlacksCommon</c> callback).
/// </summary>
public static class KlacksCommonModelCheck
{
    public const string SpeechWithoutTablesMessage =
        "The speech area is on (KlacksCommonOptions.Speech.Enabled = true) but the app's model has no speech tables: call " +
        "ApplyKlacksCommonConfigurations without KlacksCommonAreas.WithoutSpeech, or switch speech off with " +
        "options.Speech.Enabled = false in the AddKlacksCommon callback.";

    public const string SpeechTablesWithoutAreaMessage =
        "The speech area is off (KlacksCommonOptions.Speech.Enabled = false) but the app's model has the speech tables: pass " +
        "KlacksCommonAreas.WithoutSpeech to ApplyKlacksCommonConfigurations, or leave speech on.";

    public const string LlmWithoutTablesMessage =
        "The LLM area is on (KlacksCommonOptions.Llm.Enabled = true) but the app's model has no LLM tables: pass " +
        "KlacksCommonAreas.Llm to ApplyKlacksCommonConfigurations, or leave the LLM area off.";

    public const string LlmTablesWithoutAreaMessage =
        "The LLM area is off (KlacksCommonOptions.Llm.Enabled = false) but the app's model has the LLM tables: call " +
        "ApplyKlacksCommonConfigurations without KlacksCommonAreas.Llm, or switch the LLM area on with options.Llm.Enabled = true " +
        "in the AddKlacksCommon callback.";

    public const string McpWithoutTablesMessage =
        "The MCP area is on (KlacksCommonOptions.Mcp.Enabled = true) but the app's model has no MCP token table: pass " +
        "KlacksCommonAreas.Mcp to ApplyKlacksCommonConfigurations, or leave the MCP area off.";

    public const string McpTablesWithoutAreaMessage =
        "The MCP area is off (KlacksCommonOptions.Mcp.Enabled = false) but the app's model has the MCP token table: call " +
        "ApplyKlacksCommonConfigurations without KlacksCommonAreas.Mcp, or switch the MCP area on with options.Mcp.Enabled = true " +
        "in the AddKlacksCommon callback.";

    public const string AuthWithoutTablesMessage =
        "The Auth area is on (KlacksCommonOptions.Auth.Enabled = true) but the app's model has no Auth tables: pass " +
        "KlacksCommonAreas.Auth to ApplyKlacksCommonConfigurations, or leave the Auth area off.";

    public const string AuthTablesWithoutAreaMessage =
        "The Auth area is off (KlacksCommonOptions.Auth.Enabled = false) but the app's model has the Auth tables: call " +
        "ApplyKlacksCommonConfigurations without KlacksCommonAreas.Auth, or switch the Auth area on with options.Auth.Enabled = true " +
        "in the AddKlacksCommon callback.";

    public const string DevicesWithoutTablesMessage =
        "The Devices area is on (KlacksCommonOptions.Devices.Enabled = true) but the app's model has no Devices tables: pass " +
        "KlacksCommonAreas.Devices to ApplyKlacksCommonConfigurations, or leave the Devices area off.";

    public const string DevicesTablesWithoutAreaMessage =
        "The Devices area is off (KlacksCommonOptions.Devices.Enabled = false) but the app's model has the Devices tables: call " +
        "ApplyKlacksCommonConfigurations without KlacksCommonAreas.Devices, or switch the Devices area on with options.Devices.Enabled = true " +
        "in the AddKlacksCommon callback.";

    public const string McpClientWithoutTablesMessage =
        "The McpClient area is on (KlacksCommonOptions.McpClient.Enabled = true) but the app's model has no McpClient tables: pass " +
        "KlacksCommonAreas.McpClient to ApplyKlacksCommonConfigurations, or leave the McpClient area off.";

    public const string McpClientTablesWithoutAreaMessage =
        "The McpClient area is off (KlacksCommonOptions.McpClient.Enabled = false) but the app's model has the McpClient tables: call " +
        "ApplyKlacksCommonConfigurations without KlacksCommonAreas.McpClient, or switch the McpClient area on with options.McpClient.Enabled = true " +
        "in the AddKlacksCommon callback.";

    private static readonly Type[] McpClientEntities =
        [typeof(McpClientConnection), typeof(McpClientTool), typeof(McpClientCall), typeof(McpClientAuditKey)];

    private static readonly Type[] DevicesEntities = [typeof(PairedDevice), typeof(DeviceEvent), typeof(DeviceAuditKey)];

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
    /// <returns>The messages of all mismatches; empty when model and switches agree</returns>
    public static IReadOnlyList<string> Mismatches(
        IModel model, bool speechEnabled, bool llmEnabled, bool mcpEnabled = false, bool authEnabled = false, bool devicesEnabled = false,
        bool mcpClientEnabled = false)
    {
        var mismatches = new List<string>();
        AddMismatch(mismatches, model, SpeechEntities, speechEnabled, SpeechWithoutTablesMessage, SpeechTablesWithoutAreaMessage);
        AddMismatch(mismatches, model, LlmEntities, llmEnabled, LlmWithoutTablesMessage, LlmTablesWithoutAreaMessage);
        AddMismatch(mismatches, model, McpEntities, mcpEnabled, McpWithoutTablesMessage, McpTablesWithoutAreaMessage);
        AddMismatch(mismatches, model, AuthEntities, authEnabled, AuthWithoutTablesMessage, AuthTablesWithoutAreaMessage);
        AddMismatch(mismatches, model, DevicesEntities, devicesEnabled, DevicesWithoutTablesMessage, DevicesTablesWithoutAreaMessage);
        AddMismatch(mismatches, model, McpClientEntities, mcpClientEnabled, McpClientWithoutTablesMessage, McpClientTablesWithoutAreaMessage);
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
