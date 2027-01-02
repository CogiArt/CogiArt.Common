// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Llm.Masking;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Llm.Masking;

[TestFixture]
public class LlmLocalModelRuleTests
{
    [TestCase("http://localhost:11434/v1/", "model-a", true)]
    [TestCase("http://ollama:11434/v1/", "model-a", true)]
    [TestCase("http://192.168.1.20:11434/", "model-a", true)]
    [TestCase("http://100.101.102.103:11434/", "model-a", true)]
    [TestCase("http://169.254.10.20/", "model-a", true)]
    [TestCase("http://modelbox.lan/", "model-a", true)]
    [TestCase("http://localhost:11434/v1/", "model-a:cloud", false)]
    [TestCase("http://localhost:11434/v1/", "model-a-CLOUD ", false)]
    [TestCase("https://api.example.com/v1/", "model-a", false)]
    [TestCase("https://ai./v1/", "model-a", false)]
    [TestCase("http://localhost.:11434/v1/", "model-a", true)]
    [TestCase("http://modelbox.lan./", "model-a", true)]
    [TestCase("http://[2002:102:304::1]/", "model-a", false)]
    [TestCase("file:///model", "model-a", false)]
    [TestCase("not an address", "model-a", false)]
    [TestCase(null, "model-a", false)]
    public void Only_a_model_that_answers_in_the_own_network_is_local(string? address, string modelId, bool local) =>
        LlmLocalModelRule.IsLocal(address, modelId).ShouldBe(local);
}
