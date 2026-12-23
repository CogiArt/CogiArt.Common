// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Speech.Glossary;
using CogiArt.Common.Api.Speech.Settings;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Integration;

/// <summary>
/// The names below are copied from Auditus' model snapshot (3e584f76): when they match, an app that switches to the library keeps
/// its speech tables and data as they are.
/// </summary>
[TestFixture]
public class SpeechModelNameTests
{
    [Test]
    public void Speech_setting_names_match_the_auditus_snapshot()
    {
        using var context = TestDatabase.CreateContext();
        var entity = context.GetService<IDesignTimeModel>().Model.FindEntityType(typeof(SpeechSetting)).ShouldNotBeNull();
        var table = StoreObjectIdentifier.Table("speech_setting");

        entity.GetTableName().ShouldBe("speech_setting");
        entity.FindPrimaryKey().ShouldNotBeNull().GetName().ShouldBe("pk_speech_setting");
        Column(entity, nameof(SpeechSetting.Id), table).ShouldBe(("id", "integer", false));
        Column(entity, nameof(SpeechSetting.Engine), table).ShouldBe(("engine", "integer", false));
        Column(entity, nameof(SpeechSetting.SpokenReplies), table).ShouldBe(("spoken_replies", "boolean", true));
        Column(entity, nameof(SpeechSetting.ReplyVoice), table).ShouldBe(("reply_voice", "character varying(16)", true));
        Column(entity, nameof(SpeechSetting.AiCorrection), table).ShouldBe(("ai_correction", "boolean", true));
        Column(entity, nameof(SpeechSetting.Cleanup), table).ShouldBe(("cleanup", "boolean", true));
        Column(entity, nameof(SpeechSetting.RecognitionModel), table).ShouldBe(("recognition_model", "character varying(40)", true));
        Column(entity, nameof(SpeechSetting.SpeechPauseMs), table).ShouldBe(("speech_pause_ms", "integer", true));
        Column(entity, nameof(SpeechSetting.UpdatedUtc), table).ShouldBe(("updated_utc", "timestamp with time zone", false));
        entity.FindProperty(nameof(SpeechSetting.Id))!.ValueGenerated.ShouldBe(ValueGenerated.Never);
        entity.GetForeignKeys().ShouldBeEmpty();
        entity.GetIndexes().ShouldBeEmpty();

        var checks = entity.GetCheckConstraints().ToDictionary(check => check.Name!, check => check.Sql);
        checks.ShouldBe(new Dictionary<string, string>
        {
            ["ck_speech_setting_single_row"] = "id = 1",
            ["ck_speech_setting_reply_voice"] =
                "reply_voice IN ('supertonic:F1', 'supertonic:F2', 'supertonic:F3', 'supertonic:F4', 'supertonic:F5', 'supertonic:M1', 'supertonic:M2', 'supertonic:M3', 'supertonic:M4', 'supertonic:M5')",
            ["ck_speech_setting_recognition_model"] =
                "recognition_model IN ('parakeet-tdt-0.6b-v3-int8', 'ribbon-1-int8', 'cloud-openai', 'cloud-mistral', 'cloud-groq')",
        }, ignoreOrder: true);
    }

    [Test]
    public void Speech_glossary_entry_names_match_the_auditus_snapshot()
    {
        using var context = TestDatabase.CreateContext();
        var entity = context.GetService<IDesignTimeModel>().Model.FindEntityType(typeof(SpeechGlossaryEntry)).ShouldNotBeNull();
        var table = StoreObjectIdentifier.Table("speech_glossary_entry");

        entity.GetTableName().ShouldBe("speech_glossary_entry");
        entity.FindPrimaryKey().ShouldNotBeNull().GetName().ShouldBe("pk_speech_glossary_entry");
        Column(entity, nameof(SpeechGlossaryEntry.Id), table).ShouldBe(("id", "uuid", false));
        Column(entity, nameof(SpeechGlossaryEntry.Term), table).ShouldBe(("term", "character varying(60)", false));
        Column(entity, nameof(SpeechGlossaryEntry.Mishearings), table).ShouldBe(("mishearings", "text[]", false));
        Column(entity, nameof(SpeechGlossaryEntry.CreatedUtc), table).ShouldBe(("created_utc", "timestamp with time zone", false));
        Column(entity, nameof(SpeechGlossaryEntry.UpdatedUtc), table).ShouldBe(("updated_utc", "timestamp with time zone", false));
        entity.FindProperty(nameof(SpeechGlossaryEntry.Id))!.ValueGenerated.ShouldBe(ValueGenerated.Never);
        entity.GetIndexes().ShouldBeEmpty();
        entity.GetForeignKeys().ShouldBeEmpty();
        entity.GetCheckConstraints().ShouldBeEmpty();
    }

    private static (string?, string?, bool) Column(IEntityType entity, string property, StoreObjectIdentifier table)
    {
        var column = entity.FindProperty(property).ShouldNotBeNull();
        return (column.GetColumnName(table), column.GetColumnType(table), column.IsColumnNullable(table));
    }
}
