// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Common.Api.Llm.Settings;
using Klacks.Common.Api.Llm.Sync;
using Klacks.Common.Api.Llm.Tasks;
using Klacks.Common.Api.Speech.Glossary;
using Klacks.Common.Api.Speech.Settings;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Klacks.Common.Api.Core;

/// <summary>
/// Compares the app's EF model with the area switches: with speech on the model must hold all speech tables, with speech off none of
/// them; the same for the LLM area. Only the model is read, never the database. Each mismatch gives a message that names the switch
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

    private static readonly Type[] SpeechEntities = [typeof(SpeechSetting), typeof(SpeechGlossaryEntry)];

    private static readonly Type[] LlmEntities =
        [typeof(LlmProviderSetting), typeof(LlmModelSetting), typeof(LlmModelSyncLog), typeof(LlmTaskModel)];

    /// <param name="model">The app's model</param>
    /// <param name="speechEnabled">The speech switch</param>
    /// <param name="llmEnabled">The LLM switch</param>
    /// <returns>The messages of all mismatches; empty when model and switches agree</returns>
    public static IReadOnlyList<string> Mismatches(IModel model, bool speechEnabled, bool llmEnabled)
    {
        var mismatches = new List<string>();
        AddMismatch(mismatches, model, SpeechEntities, speechEnabled, SpeechWithoutTablesMessage, SpeechTablesWithoutAreaMessage);
        AddMismatch(mismatches, model, LlmEntities, llmEnabled, LlmWithoutTablesMessage, LlmTablesWithoutAreaMessage);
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
