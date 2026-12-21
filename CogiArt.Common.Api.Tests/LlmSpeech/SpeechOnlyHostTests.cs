// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Llm;
using CogiArt.Common.Api.Llm.Secrets;
using CogiArt.Common.Api.Preferences;
using CogiArt.Common.Api.Speech;
using CogiArt.Common.Api.Speech.Cloud;
using CogiArt.Common.Api.Speech.Correction;
using CogiArt.Common.Api.Speech.PostProcess;
using CogiArt.Common.Api.Speech.Status;
using CogiArt.Common.Api.Speech.Stt;
using CogiArt.Common.Api.Speech.Transcription;
using CogiArt.Common.Api.Tests.Api;
using CogiArt.Common.Api.Tests.Integration;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Shouldly;

namespace CogiArt.Common.Api.Tests.LlmSpeech;

/// <summary>
/// An app that uses only the speech area needs nothing of the LLM area: no Data Protection, no secret purpose, no LLM tables. Its
/// correction is skipped and no cloud model is offered (the speech area's own defaults), the host builds with the container's checks
/// on (Development) and no command ever names an LLM table. Only an app that opts into the LLM area (<see cref="KcLlmOptions.Enabled"/>)
/// gets the bridges as the speech defaults, and only such an app may map the LLM endpoints.
/// </summary>
[TestFixture]
[NonParallelizable]
public class SpeechOnlyHostTests
{
    private const string TranscribePath = "/api/speech/transcribe";
    private const string SettingsPath = "/api/speech/settings";
    private const string ServiceAddress = "https://stt.example.org:8443/base/";
    private const string Heard = "Guten Tag zusammen";

    [SetUp]
    public Task SetUp() => TestDatabase.ResetAsync();

    [Test]
    public void Without_the_llm_area_the_speech_defaults_are_no_model_and_no_cloud_and_no_llm_service_is_registered()
    {
        var services = new ServiceCollection().AddCogiArtCommon<TestDbContext>(_ => { });

        services.Single(descriptor => descriptor.ServiceType == typeof(ISpeechCorrectionModelResolver)).ImplementationType
            .ShouldBe(typeof(NoSpeechCorrectionModel));
        services.Single(descriptor => descriptor.ServiceType == typeof(ISpeechPostProcessModelResolver)).ImplementationType
            .ShouldBe(typeof(NoSpeechPostProcessModel));
        services.Single(descriptor => descriptor.ServiceType == typeof(ICloudSpeechProviderSource)).ImplementationType
            .ShouldBe(typeof(NoCloudSpeechProviders));
        services.ShouldNotContain(descriptor => descriptor.ServiceType == typeof(ISecretProtector));
    }

    [Test]
    public async Task A_speech_only_host_without_data_protection_and_llm_tables_transcribes_with_the_correction_skipped()
    {
        using var service = new FakeLocalSttService((_, _) => Task.FromResult(Json($"{{\"text\":\"{Heard}\"}}")));
        await using var app = await StartSpeechOnlyAsync(service);
        var client = app.GetTestClient();
        app.Services.GetRequiredService<SpeechModelInstallStatus>().AllReady();
        (await client.PutAsJsonAsync(SettingsPath, new { engine = "LocalStt" })).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var response = await client.PostAsync($"{TranscribePath}?language=de", WavContent(TestWav.Pcm16Mono()));

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        body.GetProperty("text").GetString().ShouldBe(Heard);
        body.GetProperty("correction").GetString().ShouldBe(SpeechCorrectionOutcomes.Skipped);
    }

    [Test]
    public async Task A_speech_only_host_offers_no_cloud_model()
    {
        using var service = new FakeLocalSttService((_, _) => Task.FromResult(Json("{}")));
        await using var app = await StartSpeechOnlyAsync(service);

        var settings = JsonDocument.Parse(await app.GetTestClient().GetStringAsync(SettingsPath)).RootElement;

        settings.GetProperty("usableCloudModels").GetArrayLength().ShouldBe(0);
    }

    [Test]
    public async Task Mapping_the_llm_area_without_opting_in_stops_with_a_clear_message()
    {
        using var service = new FakeLocalSttService((_, _) => Task.FromResult(Json("{}")));
        await using var app = BuildSpeechOnly(service);

        Should.Throw<InvalidOperationException>(() => app.MapCogiArtCommonLlm((_, _) => { }))
            .Message.ShouldBe(KcLlmOptions.AreaNotEnabledMessage);
    }

    [Test]
    public void Without_the_llm_area_an_empty_secret_purpose_does_not_stop_the_start()
    {
        using var provider = new ServiceCollection()
            .AddLogging()
            .AddCogiArtCommon<TestDbContext>(_ => { })
            .BuildServiceProvider();

        provider.GetRequiredService<Microsoft.Extensions.Options.IOptions<CogiArtCommonOptions>>().Value.Llm.Enabled.ShouldBeFalse();
    }

    private static async Task<WebApplication> StartSpeechOnlyAsync(FakeLocalSttService service)
    {
        var app = BuildSpeechOnly(service);
        app.MapCogiArtCommonPreferences((_, _) => { });
        app.MapCogiArtCommonSpeech((_, _) => { });
        await app.StartAsync();
        return app;
    }

    private static WebApplication BuildSpeechOnly(FakeLocalSttService service)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = Environments.Development });
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        builder.Services.AddDbContext<SpeechOnlyTestDbContext>(options => options
            .UseNpgsql(TestDatabase.ConnectionString)
            .UseSnakeCaseNamingConvention()
            .AddInterceptors(new TableRefusingInterceptor(TableRefusingInterceptor.Llm)));
        builder.Services.ConfigureHttpJsonOptions(options => options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
        builder.Services.AddCogiArtCommon<SpeechOnlyTestDbContext>(options => options.Speech.LocalSttUrl = ServiceAddress);
        builder.Services.WithoutModelInstaller();
        builder.Services.AddHttpClient(LocalSttContract.HttpClientName).ConfigurePrimaryHttpMessageHandler(() => service);
        builder.Services.AddProblemDetails();
        return builder.Build();
    }

    private static ByteArrayContent WavContent(byte[] body)
    {
        var content = new ByteArrayContent(body);
        content.Headers.ContentType = new MediaTypeHeaderValue(SpeechRules.WavMediaType);
        return content;
    }

    private static HttpResponseMessage Json(string body) =>
        new(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
}
