// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CogiArt.Common.Api.AppLink.Linked;
using CogiArt.Common.Api.Speech.Cloud;
using CogiArt.Common.Api.Tests.Integration;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Api;

/// <summary>
/// The permission for an own cloud choice comes from choosing the model, or from the consent button: saving the form with the model it
/// already had answers no open question.
/// </summary>
[TestFixture]
[NonParallelizable]
public class SpeechOwnCloudConsentEndpointTests
{
    private const string SettingsPath = "/api/speech/settings";
    private const string StatusPath = "/api/speech/status";
    private const string ConsentPath = "/api/speech/settings/cloud-consent";
    private const string Host = "cloud.test";
    private const string MovedHost = "elsewhere.test";
    private const string LocalModel = "parakeet-tdt-0.6b-v3-int8";
    private const string MovedAddress = "https://elsewhere.test/v1/";
    private const int OtherPauseMs = 900;

    private static readonly CloudSpeechModel Cloud = CloudSpeechModels.All[0];

    private FakeCloudSpeechProviderSource _providers = null!;
    private TestHost _host = null!;
    private RestrictedSessionStartupFilter _session = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _providers = new FakeCloudSpeechProviderSource(Cloud.ProviderId) { Handler = new HttpClientHandler() };
        var store = new FakeSharedSectionStore(new FakeSharedContent());
        _session = new RestrictedSessionStartupFilter();
        _host = await TestHost.StartSpeechAsync(overrides: services =>
        {
            services.AddSingleton<ICloudSpeechProviderSource>(_providers);
            services.AddSingleton<IAppLinkSharedSectionStore>(store);
            services.AddSingleton<IStartupFilter>(_session);
        });
        await SaveAsync(new { engine = "LocalStt", recognitionModel = Cloud.Id, recognitionHost = Host });
    }

    [TearDown]
    public async Task TearDown() => await _host.DisposeAsync();

    [Test]
    public async Task Choosing_a_cloud_model_is_the_permission()
    {
        await ShouldSendAsync();
    }

    [Test]
    public async Task Saving_the_form_after_the_provider_moved_leaves_the_question_open()
    {
        _providers.Address = MovedAddress;
        await ShouldWaitAsync();

        await SaveAsync(new { engine = "LocalStt", recognitionModel = Cloud.Id, pauseMs = OtherPauseMs });

        await ShouldWaitAsync();
    }

    [Test]
    public async Task Saving_the_form_after_a_withdrawal_leaves_the_question_open()
    {
        var agreed = (await ReadAsync()).GetProperty("cloudAgreed")[0];
        using var withdraw = new HttpRequestMessage(HttpMethod.Delete, ConsentPath) { Content = JsonContent.Create(agreed) };
        (await _host.Client.SendAsync(withdraw)).EnsureSuccessStatusCode();
        await ShouldWaitAsync();

        await SaveAsync(new { engine = "LocalStt", recognitionModel = Cloud.Id, pauseMs = OtherPauseMs });

        await ShouldWaitAsync();
    }

    [Test]
    public async Task Choosing_another_model_and_back_is_a_choice()
    {
        _providers.Address = MovedAddress;
        await SaveAsync(new { engine = "LocalStt", recognitionModel = LocalModel });

        await SaveAsync(new { engine = "LocalStt", recognitionModel = Cloud.Id, recognitionHost = MovedHost });

        await ShouldSendAsync();
    }

    [Test]
    public async Task The_settings_name_the_host_of_each_usable_cloud_model()
    {
        var hosts = (await ReadAsync()).GetProperty("cloudModelHosts");

        hosts.EnumerateArray().Select(entry => (entry.GetProperty("model").GetString(), entry.GetProperty("host").GetString()))
            .ShouldContain((Cloud.Id, Host));
    }

    [TestCase(null)]
    [TestCase(Host)]
    public async Task A_choice_without_the_host_that_was_shown_is_refused_and_stores_nothing(string? shown)
    {
        await SaveAsync(new { engine = "LocalStt", recognitionModel = LocalModel });
        _providers.Address = MovedAddress;

        var response = await _host.Client.PutAsJsonAsync(SettingsPath, new { engine = "LocalStt", recognitionModel = Cloud.Id, recognitionHost = shown });

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await ReadAsync()).GetProperty("recognitionModel").GetString().ShouldBe(LocalModel);
    }

    [Test]
    public async Task A_session_opened_with_a_recovery_code_agrees_to_nothing_new()
    {
        await SaveAsync(new { engine = "LocalStt", recognitionModel = LocalModel });
        _providers.Address = MovedAddress;
        _session.Restricted = true;

        var response = await _host.Client.PutAsJsonAsync(SettingsPath, new { engine = "LocalStt", recognitionModel = Cloud.Id, recognitionHost = MovedHost });

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await ReadAsync()).GetProperty("recognitionModel").GetString().ShouldBe(LocalModel);
    }

    [Test]
    public async Task While_a_choice_waits_saving_something_else_does_not_switch_speech_off_for_good()
    {
        _providers.Address = MovedAddress;
        var shown = (await ReadAsync()).GetProperty("engine").GetString();
        await SaveAsync(new { engine = shown, pauseMs = OtherPauseMs });
        var question = (await ReadAsync()).GetProperty("cloudQuestions")[0];

        (await _host.Client.PostAsJsonAsync(ConsentPath, question)).EnsureSuccessStatusCode();

        await ShouldSendAsync();
    }

    private async Task SaveAsync(object body) => (await _host.Client.PutAsJsonAsync(SettingsPath, body)).EnsureSuccessStatusCode();

    private async Task<JsonElement> ReadAsync() => await _host.Client.GetFromJsonAsync<JsonElement>(SettingsPath);

    private async Task ShouldSendAsync()
    {
        var settings = await ReadAsync();
        settings.GetProperty("engine").GetString().ShouldBe("LocalStt");
        settings.TryGetProperty("cloudQuestions", out _).ShouldBeFalse();
    }

    private async Task ShouldWaitAsync()
    {
        var settings = await ReadAsync();
        settings.GetProperty("engine").GetString().ShouldBe("LocalStt");
        settings.GetProperty("cloudQuestions").GetArrayLength().ShouldBe(1);
        var status = await _host.Client.GetFromJsonAsync<JsonElement>(StatusPath);
        status.GetProperty("ready").GetBoolean().ShouldBeFalse();
        status.GetProperty("cloudConsentNeeded").GetBoolean().ShouldBeTrue();
    }
}
