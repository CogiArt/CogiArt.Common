// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;
using CogiArt.Common.Api.LlmSpeech;
using CogiArt.Common.Api.Speech.Cloud;
using CogiArt.Common.Api.Speech.Correction;
using CogiArt.Common.Api.Speech.PostProcess;
using CogiArt.Common.Api.Tests.Api;
using CogiArt.Common.Api.Tests.Architecture;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CogiArt.Common.Api.Tests.LlmSpeech;

/// <summary>
/// With the LLM area switched on (as on the test host) the two bridges are the speech area's defaults when the app registered none before
/// <c>AddCogiArtCommon</c> (without it see <see cref="SpeechOnlyHostTests"/>); and the speech area
/// and the LLM area never name each other (only the bridge folder knows both).
/// </summary>
[TestFixture]
[NonParallelizable]
public partial class BridgeRegistrationTests
{
    [Test]
    public async Task Without_app_ports_the_bridges_are_the_defaults()
    {
        await using var host = await TestHost.StartLlmAsync();
        await using var scope = host.Services.CreateAsyncScope();

        scope.ServiceProvider.GetRequiredService<ISpeechCorrectionModelResolver>().ShouldBeOfType<LlmTaskSpeechCorrectionModelResolver>();
        scope.ServiceProvider.GetRequiredService<ISpeechPostProcessModelResolver>().ShouldBeOfType<LlmTaskSpeechPostProcessModelResolver>();
        scope.ServiceProvider.GetRequiredService<ICloudSpeechProviderSource>().ShouldBeOfType<StoredKeyCloudSpeechProviderClient>();
    }

    [Test]
    public async Task An_app_resolver_registered_before_AddCogiArtCommon_wins_over_the_bridge()
    {
        await using var app = TestHost.Build(
            ["de"], null, null, new LogCapture(), appPorts: services => services.AddScoped<ISpeechCorrectionModelResolver, NoSpeechCorrectionModel>());
        await using var scope = app.Services.CreateAsyncScope();

        scope.ServiceProvider.GetRequiredService<ISpeechCorrectionModelResolver>().ShouldBeOfType<NoSpeechCorrectionModel>();
        scope.ServiceProvider.GetServices<ISpeechCorrectionModelResolver>().Count().ShouldBe(1);
    }

    [Test]
    public async Task An_app_cloud_source_registered_before_AddCogiArtCommon_wins()
    {
        await using var app = TestHost.Build(
            ["de"], null, null, new LogCapture(), appPorts: services => services.AddScoped<ICloudSpeechProviderSource>(_ => new FakeCloudSpeechProviderSource()));
        await using var scope = app.Services.CreateAsyncScope();

        scope.ServiceProvider.GetRequiredService<ICloudSpeechProviderSource>().ShouldBeOfType<FakeCloudSpeechProviderSource>();
        scope.ServiceProvider.GetServices<ICloudSpeechProviderSource>().Count().ShouldBe(1);
    }

    [Test]
    public void Speech_never_references_llm_and_llm_never_references_speech()
    {
        var offending = new List<string>();
        foreach (var file in RepositoryPaths.LibrarySourceFiles())
        {
            var relative = RepositoryPaths.Relative(file).Replace('\\', '/');
            var text = File.ReadAllText(file);
            if (relative.Contains("/Speech/", StringComparison.Ordinal) && LlmNamespace().IsMatch(text))
            {
                offending.Add(relative);
            }

            if (relative.Contains("/Llm/", StringComparison.Ordinal) && SpeechNamespace().IsMatch(text))
            {
                offending.Add(relative);
            }
        }

        offending.ShouldBeEmpty();
    }

    [GeneratedRegex(@"Klacks\.Common\.Api\.Llm(?=[.;\s])")]
    private static partial Regex LlmNamespace();

    [GeneratedRegex(@"Klacks\.Common\.Api\.(Speech|LlmSpeech)(?=[.;\s])")]
    private static partial Regex SpeechNamespace();
}
