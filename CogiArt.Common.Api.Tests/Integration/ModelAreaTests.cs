// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Integration;

/// <summary>
/// The LLM tables come into an app's model only when the app asks for the LLM area: an app that uses only the speech area gets the
/// preference and speech tables and no <c>llm_</c> table; an app with the LLM area gets the four LLM tables (their names are checked
/// against the existing schema in <see cref="LlmModelNameTests"/>).
/// </summary>
[TestFixture]
public class ModelAreaTests
{
    private const string LlmTablePrefix = "llm_";

    private const string SpeechTablePrefix = "speech_";

    [Test]
    public void A_speech_only_model_has_no_llm_table()
    {
        using var context = new SpeechOnlyTestDbContext(
            new DbContextOptionsBuilder<SpeechOnlyTestDbContext>().UseNpgsql(TestDatabase.ConnectionString).UseSnakeCaseNamingConvention().Options);

        var tables = TableNames(context);

        tables.ShouldContain("owner_preference");
        tables.ShouldContain("speech_setting");
        tables.ShouldContain("speech_glossary_entry");
        tables.Where(table => table.StartsWith(LlmTablePrefix, StringComparison.Ordinal)).ShouldBeEmpty();
    }

    [Test]
    public void A_model_with_the_llm_area_has_the_four_llm_tables()
    {
        using var context = TestDatabase.CreateContext();

        TableNames(context).Where(table => table.StartsWith(LlmTablePrefix, StringComparison.Ordinal))
            .ShouldBe(["llm_model_setting", "llm_model_sync_log", "llm_provider_setting", "llm_task_model"], ignoreOrder: true);
    }

    [Test]
    public void A_model_without_speech_has_no_speech_table()
    {
        using var preferencesOnly = new PreferencesOnlyTestDbContext(
            new DbContextOptionsBuilder<PreferencesOnlyTestDbContext>().UseNpgsql(TestDatabase.ConnectionString).UseSnakeCaseNamingConvention().Options);
        using var llmOnly = new LlmWithoutSpeechTestDbContext(
            new DbContextOptionsBuilder<LlmWithoutSpeechTestDbContext>().UseNpgsql(TestDatabase.ConnectionString).UseSnakeCaseNamingConvention().Options);

        TableNames(preferencesOnly).ShouldBe(["owner_preference"]);
        TableNames(llmOnly).Where(table => table.StartsWith(SpeechTablePrefix, StringComparison.Ordinal)).ShouldBeEmpty();
        TableNames(llmOnly).ShouldContain("owner_preference");
        TableNames(llmOnly).Count(table => table.StartsWith(LlmTablePrefix, StringComparison.Ordinal)).ShouldBe(4);
    }

    private static List<string> TableNames(DbContext context) =>
        context.Model.GetEntityTypes().Select(entity => entity.GetTableName()).OfType<string>().Distinct().ToList();
}
