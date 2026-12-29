// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net.Http.Json;
using System.Text.Json;
using CogiArt.Common.Api.Speech.Cloud;
using CogiArt.Common.Api.Tests.Integration;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Api;

/// <summary>An app that keeps no agreements still says to which machine the recordings of a cloud model would go.</summary>
[TestFixture]
[NonParallelizable]
public class SpeechCloudRecipientEndpointTests
{
    private const string SettingsPath = "/api/speech/settings";
    private const string Host = "cloud.test";

    private static readonly CloudSpeechModel Cloud = CloudSpeechModels.All[0];

    [Test]
    public async Task An_app_without_agreements_names_the_machine_of_each_usable_cloud_model()
    {
        await TestDatabase.ResetAsync();
        var providers = new FakeCloudSpeechProviderSource(Cloud.ProviderId) { Handler = new HttpClientHandler() };
        await using var host = await TestHost.StartSpeechAsync(overrides: services => services.AddSingleton<ICloudSpeechProviderSource>(providers));

        var settings = await host.Client.GetFromJsonAsync<JsonElement>(SettingsPath);

        var recipient = settings.GetProperty("cloudModelRecipients").EnumerateArray().ShouldHaveSingleItem();
        recipient.GetProperty("model").GetString().ShouldBe(Cloud.Id);
        recipient.GetProperty("host").GetString().ShouldBe(Host);
        // The names are for showing only: choosing a model stays no agreement here.
        settings.TryGetProperty("cloudModelHosts", out _).ShouldBeFalse();
    }
}
