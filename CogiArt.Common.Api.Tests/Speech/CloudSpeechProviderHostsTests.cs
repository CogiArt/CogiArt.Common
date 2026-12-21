// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Speech.Cloud;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Speech;

/// <summary>
/// An app with a single model setting maps its base URL to the cloud speech provider by the exact host: api.openai.com, api.mistral.ai
/// and api.groq.com name their provider ids of <see cref="CloudSpeechModels"/>; any other host, a look-alike or a relative address names
/// none.
/// </summary>
[TestFixture]
public class CloudSpeechProviderHostsTests
{
    [TestCase("https://api.openai.com/v1/", CloudSpeechModels.OpenAiProviderId)]
    [TestCase("https://API.OpenAI.com/v1", CloudSpeechModels.OpenAiProviderId)]
    [TestCase("https://api.mistral.ai/v1/", CloudSpeechModels.MistralProviderId)]
    [TestCase("https://api.groq.com/openai/v1/", CloudSpeechModels.GroqProviderId)]
    public void A_known_host_names_its_provider(string baseUrl, string expected) =>
        CloudSpeechProviderHosts.ProviderIdFor(baseUrl).ShouldBe(expected);

    [TestCase("https://api.openai.com.example.org/v1/")]
    [TestCase("https://openai.com/v1/")]
    [TestCase("https://api.deepseek.com/v1/")]
    [TestCase("http://127.0.0.1:11434/v1/")]
    [TestCase("api.openai.com/v1")]
    [TestCase("")]
    [TestCase(null)]
    public void Any_other_address_names_none(string? baseUrl) =>
        CloudSpeechProviderHosts.ProviderIdFor(baseUrl).ShouldBeNull();

    [Test]
    public void Every_provider_of_the_cloud_models_has_a_host() =>
        CloudSpeechModels.All.Select(model => model.ProviderId).Distinct()
            .ShouldAllBe(id => CloudSpeechProviderHosts.Hosts.Values.Contains(id));
}
