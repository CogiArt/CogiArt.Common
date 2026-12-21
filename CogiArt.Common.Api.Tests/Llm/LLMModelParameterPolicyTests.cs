// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Llm.Providers;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Llm;

/// <summary>
/// The one place that decides whether a model takes a temperature: OpenAI's reasoning models and the newest Claude models do not,
/// chat models and the older families do; an operator declaration always wins.
/// </summary>
[TestFixture]
public class LLMModelParameterPolicyTests
{
    [TestCase("gpt-5.4", true)]
    [TestCase("o3-mini", false)]
    [TestCase("deepseek-chat", true)]
    public void Openai_compatible_models(string apiModelId, bool supported) =>
        LLMModelParameterPolicy.IsSupported(LLMParameterDefaultFamily.OpenAiCompatible, apiModelId, LLMModelParameterNames.Temperature, null)
            .ShouldBe(supported);

    [TestCase("claude-opus-4-6", true)]
    [TestCase("claude-sonnet-5", false)]
    public void Anthropic_models(string apiModelId, bool supported) =>
        LLMModelParameterPolicy.IsSupported(LLMParameterDefaultFamily.Anthropic, apiModelId, LLMModelParameterNames.Temperature, null)
            .ShouldBe(supported);

    [Test]
    public void A_parameter_without_a_rule_takes_the_fallback() =>
        LLMModelParameterPolicy.IsSupported(LLMParameterDefaultFamily.OpenAiCompatible, "o3-mini", "top_p", null, fallback: false).ShouldBeFalse();
}