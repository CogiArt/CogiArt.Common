// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Speech.Cloud;
using CogiArt.Common.Api.Speech.Settings;
using CogiArt.Common.Api.Tests.Testing;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Speech;

/// <summary>
/// A cloud model can be used only when the app names its own provider as usable; the app without a provider source has none.
/// </summary>
[TestFixture]
public class CloudSpeechProvidersTests
{
    [Test]
    public async Task Only_models_whose_provider_the_app_names_as_usable_are_usable()
    {
        var providers = new CloudSpeechProviders(new FakeCloudSpeechProviderSource(CloudSpeechModels.GroqProviderId, "anthropic"));

        (await providers.ListUsableAsync(CancellationToken.None)).ShouldBe([SpeechModelIds.CloudGroq]);
        (await providers.FindUsableAsync(CloudSpeechModels.Find(SpeechModelIds.CloudGroq)!, CancellationToken.None)).ShouldBeTrue();
        (await providers.FindUsableAsync(CloudSpeechModels.Find(SpeechModelIds.CloudOpenAi)!, CancellationToken.None)).ShouldBeFalse();
        (await providers.FindUsableAsync(CloudSpeechModels.Find(SpeechModelIds.CloudMistral)!, CancellationToken.None)).ShouldBeFalse();
    }

    [Test]
    public async Task Without_a_provider_source_no_cloud_model_is_usable()
    {
        var providers = new CloudSpeechProviders(new NoCloudSpeechProviders());

        (await providers.ListUsableAsync(CancellationToken.None)).ShouldBeEmpty();
        (await new NoCloudSpeechProviders().CreateClientAsync(CloudSpeechModels.GroqProviderId, CancellationToken.None)).ShouldBeNull();
    }

    [Test]
    public void Every_cloud_choice_has_its_model_and_no_local_model_counts_as_cloud()
    {
        CloudSpeechModels.All.Select(model => model.Id).ShouldBe(SpeechModelIds.CloudChoices);
        CloudSpeechModels.All.Select(model => model.ProviderId).ShouldBe(["openai", "mistral", "groq"]);
        SpeechModelIds.IsCloud(SpeechModelIds.Recognition).ShouldBeFalse();
        SpeechModelIds.IsCloud(SpeechModelIds.Ribbon).ShouldBeFalse();
    }
}
