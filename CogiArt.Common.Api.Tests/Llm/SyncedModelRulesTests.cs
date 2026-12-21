// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;
using CogiArt.Common.Api.Llm;
using CogiArt.Common.Api.Llm.Settings;
using CogiArt.Common.Api.Llm.Sync;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Llm;

/// <summary>
/// The rules for models the update takes from a provider's untrusted list (ported): the new model id, the clean API model id, the name.
/// </summary>
[TestFixture]
public class SyncedModelRulesTests
{
    [TestCase("groq", "llama-3.3-70b-versatile", "groq-llama-3-3-70b-versatile")]
    [TestCase("openrouter", "meta-llama/llama-3.1-8b:free", "openrouter-meta-llama-llama-3-1-8b-free")]
    [TestCase("ollama", "Llama3", "ollama-llama3")]
    [TestCase("x", "...", "x-model")]
    public void A_model_id_is_the_provider_id_and_a_slug_of_the_api_model_id(string providerId, string apiModelId, string expected)
    {
        SyncedModelRules.NewModelId(providerId, apiModelId, _ => false).ShouldBe(expected);
    }

    [Test]
    public void A_taken_model_id_gets_the_next_free_number()
    {
        var taken = new HashSet<string> { "groq-llama", "groq-llama-2" };

        SyncedModelRules.NewModelId("groq", "llama", taken.Contains).ShouldBe("groq-llama-3");
    }

    [Test]
    public void A_long_api_model_id_gives_a_model_id_that_fits_the_column_and_stays_addressable()
    {
        var first = SyncedModelRules.NewModelId("provider", new string('a', 99), _ => false);
        var second = SyncedModelRules.NewModelId("provider", new string('a', 99), id => id == first);

        first.Length.ShouldBe(LlmFieldLimits.ModelIdLength);
        second.Length.ShouldBe(LlmFieldLimits.ModelIdLength);
        second.ShouldEndWith("-2");
        Regex.IsMatch(second, LlmModelIdRules.AddressablePattern).ShouldBeTrue();
    }

    [TestCase("gpt-4o", true)]
    [TestCase("meta/llama-3", true)]
    [TestCase("", false)]
    [TestCase("bad\u0007id", false)]
    [TestCase("bad\u202eid", false)]
    [TestCase("bad id\n", false)]
    [TestCase("model?x=1", false)]
    [TestCase("model#frag", false)]
    [TestCase("model%2F", false)]
    [TestCase("model\\x", false)]
    [TestCase("../models", false)]
    [TestCase("a..b", false)]
    [TestCase("meta-llama/llama-3.1-8b:free", true)]
    public void Only_a_clean_api_model_id_that_fits_the_column_is_taken(string apiModelId, bool usable)
    {
        SyncedModelRules.IsUsableApiModelId(apiModelId).ShouldBe(usable);
        SyncedModelRules.IsUsableApiModelId(new string('a', LlmFieldLimits.ModelIdLength + 1)).ShouldBeFalse();
    }

    [Test]
    public void A_model_name_is_cleaned_of_control_and_format_characters_and_capped()
    {
        SyncedModelRules.CleanName(" GPT\u202e-4o\u0000 ", "gpt-4o").ShouldBe("GPT-4o");
        SyncedModelRules.CleanName(new string('n', 500), "id").Length.ShouldBe(SyncedModelRules.ModelNameMaxLength);
        SyncedModelRules.CleanName("\u200b", "gpt-4o").ShouldBe("gpt-4o");
        SyncedModelRules.CleanName(null, "gpt-4o").ShouldBe("gpt-4o");
    }

    [TestCase("text-embedding-3-small", true)]
    [TestCase("whisper-1", true)]
    [TestCase("tts-1-hd", true)]
    [TestCase("dall-e-3", true)]
    [TestCase("omni-moderation-latest", true)]
    [TestCase("gpt-4o-realtime-preview", true)]
    [TestCase("o3-deep-research", true)]
    [TestCase("sonar-deep-research", true)]
    [TestCase("gpt-4o-mini", false)]
    [TestCase("deepseek-chat", false)]
    public void A_model_whose_id_names_a_non_chat_kind_is_recognised(string apiModelId, bool nonChat)
    {
        NonChatModelPatterns.IsLikelyNonChatModel(apiModelId).ShouldBe(nonChat);
    }
}
