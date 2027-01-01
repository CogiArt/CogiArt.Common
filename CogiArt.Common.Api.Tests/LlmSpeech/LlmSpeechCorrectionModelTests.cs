// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Llm.Providers;
using CogiArt.Common.Api.LlmSpeech;
using CogiArt.Common.Api.Speech.Correction;
using NSubstitute;
using Shouldly;

namespace CogiArt.Common.Api.Tests.LlmSpeech;

[TestFixture]
public class LlmSpeechCorrectionModelTests
{
    [TestCase("https://ai.example.com/v1/", "ai.example.com")]
    [TestCase("https://ai.example.com:8443/v1/", "ai.example.com:8443")]
    [TestCase(null, "")]
    public void A_cloud_service_is_the_provider_and_the_host_of_its_address_never_the_model(string? address, string host)
    {
        var model = new LlmSpeechCorrectionModel(
            new ConfiguredLlm(Substitute.For<ILLMProvider>(), "model-a", null, "Provider", address));

        model.CloudService.ShouldBe(new SpeechCloudService("Provider", host));
    }

    [Test]
    public void A_local_address_is_no_cloud_service()
    {
        var model = new LlmSpeechCorrectionModel(new ConfiguredLlm(
            Substitute.For<ILLMProvider>(), "model-a", "http://localhost:1234/v1/", "Local", "http://localhost:1234/v1/"));

        model.CloudService.ShouldBeNull();
    }

    [Test]
    public void A_model_a_local_service_passes_on_is_a_cloud_service() =>
        new LlmSpeechCorrectionModel(new ConfiguredLlm(
            Substitute.For<ILLMProvider>(), "model-a:cloud", "http://localhost:1234/v1/", "Local", "http://localhost:1234/v1/"))
            .CloudService.ShouldNotBeNull();

    [TestCase(true)]
    [TestCase(false)]
    public void It_says_that_it_masks_when_its_provider_does_and_then_refuses_a_withheld_code(bool masked)
    {
        var model = new LlmSpeechCorrectionModel(new ConfiguredLlm(Substitute.For<ILLMProvider>(), "model-a", IsMasked: masked));

        model.MasksText.ShouldBe(masked);
        model.HasLeftover("Gruss an […]").ShouldBe(masked);
        model.HasLeftover("Gruss an Anna").ShouldBeFalse();
        model.MayCarry("Anna").ShouldBeTrue();
    }
}
