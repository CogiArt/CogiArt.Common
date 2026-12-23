// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Speech;
using CogiArt.Common.Api.Speech.Install;
using CogiArt.Common.Api.Tests.Api;
using CogiArt.Common.Api.Tests.Integration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using System.Net.Http.Json;
using CogiArt.Common.Api.Speech.Settings;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Speech;

[TestFixture]
public class SpeechSettingsOnlyTests
{
    [Test]
    public async Task A_house_without_a_local_service_keeps_a_chosen_local_model()
    {
        await TestDatabase.ResetAsync();
        await using var host = await TestHost.StartSpeechAsync(speech =>
        {
            speech.SettingsOnly = true;
            speech.LocalSttAvailable = false;
        });

        using var saved = await host.Client.PutAsJsonAsync(
            "/api/speech/settings", new { engine = "LocalStt", recognitionModel = SpeechModelIds.Recognition });

        saved.IsSuccessStatusCode.ShouldBeTrue(await saved.Content.ReadAsStringAsync());
        (await host.Client.GetStringAsync("/api/speech/settings"))
            .ShouldContain($"\"recognitionModel\":\"{SpeechModelIds.Recognition}\"");
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task Settings_only_maps_no_recognition_and_no_read_aloud(bool settingsOnly)
    {
        await using var host = await TestHost.StartSpeechAsync(speech => speech.SettingsOnly = settingsOnly);
        (await host.Client.GetStringAsync("/api/speech/settings")).ShouldContain($"\"settingsOnly\":{(settingsOnly ? "true" : "false")}");

        var routes = host.SpeechKindsByRoute.Select(entry => entry.Route).ToList();

        routes.ShouldContain(SpeechRoutes.Settings);
        routes.ShouldContain(SpeechRoutes.Glossary);
        routes.Contains(SpeechRoutes.Transcribe).ShouldBe(!settingsOnly);
        routes.Contains(SpeechRoutes.Synthesize).ShouldBe(!settingsOnly);
    }

    [TestCase(false)]
    [TestCase(true)]
    public void Settings_only_installs_no_speech_model(bool settingsOnly)
    {
        var services = new ServiceCollection();

        services.AddCogiArtCommon<TestDbContext>(options => options.Speech.SettingsOnly = settingsOnly);

        services.Any(descriptor =>
                descriptor.ServiceType == typeof(IHostedService) && descriptor.ImplementationType == typeof(SpeechModelInstallService))
            .ShouldBe(!settingsOnly);
    }
}
