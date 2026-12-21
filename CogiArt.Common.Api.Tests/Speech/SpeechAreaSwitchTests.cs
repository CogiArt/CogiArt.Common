// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Llm;
using CogiArt.Common.Api.Preferences;
using CogiArt.Common.Api.Speech;
using CogiArt.Common.Api.Speech.Settings;
using CogiArt.Common.Api.Tests.Integration;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Speech;

/// <summary>
/// The speech area is optional like the LLM area, but on by default (no change for an app that says nothing). Switched off in the
/// <c>AddCogiArtCommon</c> callback, nothing of it is registered, its endpoints cannot be mapped, its address is not checked and an app
/// that passes <see cref="CogiArtCommonAreas.WithoutSpeech"/> has no speech table. A host with only colour scheme and language and a
/// headless host with the LLM area but no speech both build with the container's checks on (Development) and never name a speech table.
/// </summary>
[TestFixture]
[NonParallelizable]
public class SpeechAreaSwitchTests
{
    private const string SpeechNamespace = "CogiArt.Common.Api.Speech";
    private const string LlmSpeechNamespace = "CogiArt.Common.Api.LlmSpeech";
    private const string TestSecretPurpose = "CogiArt.Common.Tests.Secrets.v1";

    [SetUp]
    public Task SetUp() => TestDatabase.ResetAsync();

    [Test]
    public void Speech_is_on_by_default_and_registered_without_a_word_of_the_app()
    {
        new KcSpeechOptions().Enabled.ShouldBeTrue();

        new ServiceCollection().AddCogiArtCommon<TestDbContext>().ShouldContain(descriptor => descriptor.ServiceType == typeof(SpeechSettingsService));
    }

    [Test]
    public void Without_speech_nothing_of_the_speech_area_is_registered()
    {
        var services = new ServiceCollection().AddCogiArtCommon<PreferencesOnlyTestDbContext>(options => options.Speech.Enabled = false);

        SpeechDescriptors(services).ShouldBeEmpty();
        services.ShouldContain(descriptor => descriptor.ServiceType == typeof(OwnerPreferenceService));
    }

    [Test]
    public void With_the_llm_area_and_without_speech_the_llm_area_is_registered_but_neither_speech_nor_the_bridges()
    {
        var services = new ServiceCollection().AddCogiArtCommon<LlmWithoutSpeechTestDbContext>(options =>
        {
            options.Speech.Enabled = false;
            options.Llm.Enabled = true;
            options.Llm.SecretPurpose = TestSecretPurpose;
        });

        SpeechDescriptors(services).ShouldBeEmpty();
        services.ShouldContain(descriptor => descriptor.ServiceType == typeof(CogiArt.Common.Api.Llm.Settings.LlmProviderService));
    }

    [Test]
    public void Switching_speech_off_outside_the_AddCogiArtCommon_callback_stops_the_start()
    {
        using var provider = new ServiceCollection()
            .AddLogging()
            .AddCogiArtCommon<TestDbContext>(_ => { })
            .Configure<CogiArtCommonOptions>(options => options.Speech.Enabled = false)
            .BuildServiceProvider();

        Should.Throw<OptionsValidationException>(() => provider.GetRequiredService<IOptions<CogiArtCommonOptions>>().Value)
            .Message.ShouldContain(KcSpeechOptions.EnabledOutsideCallbackMessage);
    }

    [Test]
    public void Without_speech_a_malformed_speech_address_does_not_stop_the_start()
    {
        using var provider = new ServiceCollection()
            .AddLogging()
            .AddCogiArtCommon<PreferencesOnlyTestDbContext>(options =>
            {
                options.Speech.Enabled = false;
                options.Speech.LocalSttUrl = "not an address";
            })
            .BuildServiceProvider();

        provider.GetRequiredService<IOptions<CogiArtCommonOptions>>().Value.Speech.Enabled.ShouldBeFalse();
    }

    [Test]
    public async Task Mapping_speech_without_the_area_stops_with_a_clear_message()
    {
        await using var app = BuildPreferencesOnly();

        Should.Throw<InvalidOperationException>(() => app.MapCogiArtCommonSpeech((_, _) => { }))
            .Message.ShouldBe(KcSpeechOptions.AreaNotEnabledMessage);
    }

    [Test]
    public async Task A_theme_and_language_only_host_starts_and_serves_the_preferences_without_a_speech_or_llm_table()
    {
        await using var app = BuildPreferencesOnly();
        app.MapCogiArtCommonPreferences((_, _) => { });
        await app.StartAsync();
        var client = app.GetTestClient();

        (await client.GetAsync("/api/preferences")).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await client.PutAsJsonAsync("/api/preferences/theme", new { theme = "dark" })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await client.GetAsync("/api/speech/settings")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task A_headless_host_with_the_llm_area_and_without_speech_serves_the_llm_area_without_a_speech_table()
    {
        var builder = NewBuilder();
        builder.Services.AddDbContext<LlmWithoutSpeechTestDbContext>(options => options
            .UseNpgsql(TestDatabase.ConnectionString)
            .UseSnakeCaseNamingConvention()
            .AddInterceptors(new TableRefusingInterceptor(TableRefusingInterceptor.Speech)));
        builder.Services.AddSingleton<IDataProtectionProvider>(new EphemeralDataProtectionProvider());
        builder.Services.AddCogiArtCommon<LlmWithoutSpeechTestDbContext>(options =>
        {
            options.Speech.Enabled = false;
            options.Llm.Enabled = true;
            options.Llm.SecretPurpose = TestSecretPurpose;
            options.Llm.Tasks = [new KcLlmTask("writing", "app.task.writing"), new KcLlmTask(LlmTaskKeys.SpeechCorrection, "app.task.speech")];
        });
        await using var app = builder.Build();
        app.MapCogiArtCommonPreferences((_, _) => { });
        app.MapCogiArtCommonLlm((_, _) => { });
        await app.StartAsync();
        var client = app.GetTestClient();

        (await client.GetAsync("/api/llm/providers")).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await client.GetAsync("/api/llm/tasks")).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await client.GetAsync("/api/speech/status")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    private static List<ServiceDescriptor> SpeechDescriptors(IServiceCollection services) =>
        services.Where(descriptor => InSpeechArea(descriptor.ServiceType) || InSpeechArea(descriptor.ImplementationType)).ToList();

    private static bool InSpeechArea(Type? type) =>
        type?.Namespace is { } name
        && (name == SpeechNamespace || name.StartsWith(SpeechNamespace + ".", StringComparison.Ordinal) || name == LlmSpeechNamespace);

    private static WebApplication BuildPreferencesOnly()
    {
        var builder = NewBuilder();
        builder.Services.AddDbContext<PreferencesOnlyTestDbContext>(options => options
            .UseNpgsql(TestDatabase.ConnectionString)
            .UseSnakeCaseNamingConvention()
            .AddInterceptors(
                new TableRefusingInterceptor(TableRefusingInterceptor.Speech),
                new TableRefusingInterceptor(TableRefusingInterceptor.Llm)));
        builder.Services.AddCogiArtCommon<PreferencesOnlyTestDbContext>(options => options.Speech.Enabled = false);
        return builder.Build();
    }

    private static WebApplicationBuilder NewBuilder()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = Environments.Development });
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        builder.Services.ConfigureHttpJsonOptions(options => options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
        builder.Services.AddProblemDetails();
        return builder;
    }
}
