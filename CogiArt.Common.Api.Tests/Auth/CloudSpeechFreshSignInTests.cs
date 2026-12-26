// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using CogiArt.Common.Api.AppLink.Linked;
using CogiArt.Common.Api.Auth;
using CogiArt.Common.Api.Auth.Endpoints;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Llm;
using CogiArt.Common.Api.Llm.Settings;
using CogiArt.Common.Api.Speech;
using CogiArt.Common.Api.Speech.Cloud;
using CogiArt.Common.Api.Tests.Api;
using CogiArt.Common.Api.Tests.Integration;
using CogiArt.Common.Api.Tests.Mcp;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Auth;

/// <summary>
/// With the library's Auth area, choosing a cloud speech model, agreeing to a cloud service and the first internet model for the
/// correction of dictated texts need a fresh sign-in; a change between internet models, other tasks, other speech settings, a local model, switching off and withdrawing do not.
/// </summary>
[TestFixture]
[NonParallelizable]
public class CloudSpeechFreshSignInTests
{
    private const string Settings = "/" + SpeechRoutes.Settings;
    private const string Consent = "/" + SpeechRoutes.CloudConsent;
    private const string LocalModel = "parakeet-tdt-0.6b-v3-int8";
    private const string Host = "cloud.test";
    private const string MovedHost = "elsewhere.test";
    private const string OtherTask = "writing";
    private const string Near = "near";
    private const string Far = "far";
    private const string AlsoFar = "also-far";

    private static readonly CloudSpeechModel Cloud = CloudSpeechModels.All[0];
    private static readonly object ChoosesCloud = new { engine = "LocalStt", recognitionModel = Cloud.Id, recognitionHost = Host };
    private static readonly object Moved = new { kind = "recognition", service = Cloud.ServiceName, host = MovedHost };

    private AuthTestHost _host = null!;
    private ManualTimeProvider _time = null!;
    private FakeCloudSpeechProviderSource _providers = null!;
    private string _cookie = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _time = new ManualTimeProvider(new DateTimeOffset(2026, 12, 25, 10, 0, 0, TimeSpan.Zero));
        _providers = new FakeCloudSpeechProviderSource(Cloud.ProviderId) { Handler = new HttpClientHandler() };
        _host = await AuthTestHost.StartAsync<AuthTestDbContext>(
            time: _time,
            common: options =>
            {
                options.Speech.Enabled = true;
                options.Speech.LocalSttUrl = TestHost.TestSpeechServiceUrl;
                options.Mcp.Enabled = true;
                KcMcpOptionsTests.Valid(options.Mcp);
                options.Llm.Enabled = true;
                options.Llm.SecretPurpose = TestHost.TestSecretPurpose;
                options.Llm.Tasks = [new KcLlmTask(LlmTaskKeys.SpeechCorrection, "label", FallbackToDefault: false), new KcLlmTask(OtherTask, "label")];
            },
            map: app =>
            {
                app.MapCogiArtCommonSpeech((endpoint, _) => endpoint.RequireScheme(KcAuthOptions.DefaultSchemeName));
                app.MapCogiArtCommonLlm((endpoint, _) => endpoint.RequireScheme(KcAuthOptions.DefaultSchemeName));
            },
            services: services =>
            {
                services.ConfigureHttpJsonOptions(options => options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
                services.WithoutModelInstaller().AddSingleton<ICloudSpeechProviderSource>(_providers);
                services.AddSingleton<IAppLinkSharedSectionStore>(new FakeSharedSectionStore(new FakeSharedContent()));
            });
        _cookie = await _host.SetUpOwnerAsync();
    }

    [TearDown]
    public async Task TearDown() => await _host.DisposeAsync();

    [Test]
    public async Task Choosing_a_cloud_model_needs_a_fresh_sign_in()
    {
        await ShouldSaveAsync(new { engine = "LocalStt", recognitionModel = LocalModel });
        _time.Advance(TimeSpan.FromHours(1));

        ShouldAskForFreshSignIn(await SaveAsync(ChoosesCloud));
        (await ModelAsync()).ShouldBe(LocalModel);

        await StepUpAsync();
        await ShouldSaveAsync(ChoosesCloud);
        (await ModelAsync()).ShouldBe(Cloud.Id);
    }

    [Test]
    public async Task Agreeing_to_a_cloud_service_needs_a_fresh_sign_in()
    {
        await ShouldSaveAsync(ChoosesCloud);
        _providers.Address = "https://" + MovedHost + "/v1/";
        _time.Advance(TimeSpan.FromHours(1));

        ShouldAskForFreshSignIn(await _host.PostAsync(Consent, Moved, _cookie));

        await StepUpAsync();
        (await _host.PostAsync(Consent, Moved, _cookie)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Test]
    public async Task Other_settings_a_local_model_switching_off_and_withdrawing_need_none()
    {
        await ShouldSaveAsync(ChoosesCloud);
        _time.Advance(TimeSpan.FromHours(1));

        await ShouldSaveAsync(new { engine = "LocalStt", recognitionModel = Cloud.Id, pauseMs = 900 });
        (await _host.SendAsync(HttpMethod.Delete, Consent, new { kind = "recognition", service = Cloud.ServiceName, host = Host }, _cookie))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);
        await ShouldSaveAsync(new { engine = "None", recognitionModel = Cloud.Id });
        await ShouldSaveAsync(new { engine = "LocalStt", recognitionModel = LocalModel });
    }

    [TestCase(null, Far, true, true)]
    [TestCase(Near, Far, true, true)]
    [TestCase(Far, AlsoFar, true, false)]
    [TestCase(Far, Near, true, false)]
    [TestCase(Far, null, true, false)]
    [TestCase(Near, Far, false, true)]
    [TestCase(Far, AlsoFar, false, false)]
    public async Task The_first_internet_model_for_the_correction_needs_a_fresh_sign_in(string? before, string? after, bool corrects, bool needsOne)
    {
        await SeedModelsAsync();
        await ShouldSaveAsync(new { engine = "LocalStt", recognitionModel = LocalModel, aiCorrection = corrects });
        await ShouldChooseAsync(LlmTaskKeys.SpeechCorrection, before);
        _time.Advance(TimeSpan.FromHours(1));

        if (needsOne)
        {
            ShouldAskForFreshSignIn(await ChooseAsync(LlmTaskKeys.SpeechCorrection, after));
            await StepUpAsync();
        }

        await ShouldChooseAsync(LlmTaskKeys.SpeechCorrection, after);
    }

    [Test]
    public async Task Switching_the_correction_on_needs_a_fresh_sign_in_when_its_model_is_on_the_internet()
    {
        await SeedModelsAsync();
        await ShouldSaveAsync(new { engine = "LocalStt", recognitionModel = LocalModel, aiCorrection = false });
        await ShouldChooseAsync(LlmTaskKeys.SpeechCorrection, Far);
        _time.Advance(TimeSpan.FromHours(1));

        ShouldAskForFreshSignIn(await SaveAsync(new { engine = "LocalStt", recognitionModel = LocalModel, aiCorrection = true }));
    }

    [Test]
    public async Task Switching_the_chosen_internet_model_on_again_needs_a_fresh_sign_in()
    {
        await SeedModelsAsync();
        await ShouldChooseAsync(LlmTaskKeys.SpeechCorrection, Far);
        await ShouldEnableAsync(Far, false);
        _time.Advance(TimeSpan.FromHours(1));

        ShouldAskForFreshSignIn(await EnableAsync(Far, true));
        await ShouldEnableAsync(AlsoFar, false);
        await ShouldEnableAsync(AlsoFar, true);
    }

    [Test]
    public async Task The_default_model_and_another_task_need_none()
    {
        await SeedModelsAsync();
        _time.Advance(TimeSpan.FromHours(1));

        await ShouldChooseAsync(OtherTask, Far);
        (await _host.SendAsync(HttpMethod.Put, ModelPath(LlmRoutes.ModelDefault, Far), cookie: _cookie)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    private async Task SeedModelsAsync()
    {
        await using var scope = _host.App.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AuthTestDbContext>();
        foreach (var (id, address) in new[] { (Near, "http://localhost:11434/v1/"), (Far, "https://ai.example.com/v1/"), (AlsoFar, "https://more.example.com/v1/") })
        {
            context.AddRange(
                new LlmProviderSetting { Id = Guid.NewGuid(), ProviderId = id, ProviderName = id, BaseUrl = address, IsEnabled = true },
                new LlmModelSetting { Id = Guid.NewGuid(), ModelId = id, ModelName = id, ApiModelId = id, ProviderId = id, IsEnabled = true });
        }

        await context.SaveChangesAsync();
    }

    private Task<HttpResponseMessage> ChooseAsync(string task, string? model) =>
        _host.SendAsync(HttpMethod.Put, "/" + LlmRoutes.Task.Replace("{taskKey}", task, StringComparison.Ordinal), new { modelId = model }, _cookie);

    private async Task ShouldChooseAsync(string task, string? model) =>
        (await ChooseAsync(task, model)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

    private static string ModelPath(string route, string model) => "/" + route.Replace("{modelId}", model, StringComparison.Ordinal);

    private Task<HttpResponseMessage> EnableAsync(string model, bool on) =>
        _host.SendAsync(HttpMethod.Put, ModelPath(LlmRoutes.ModelEnabled, model), new { isEnabled = on }, _cookie);

    private async Task ShouldEnableAsync(string model, bool on) =>
        (await EnableAsync(model, on)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

    private Task<HttpResponseMessage> SaveAsync(object change) => _host.SendAsync(HttpMethod.Put, Settings, change, _cookie);

    private async Task ShouldSaveAsync(object change)
    {
        var answer = await SaveAsync(change);
        answer.StatusCode.ShouldBe(HttpStatusCode.NoContent, await answer.Content.ReadAsStringAsync());
    }

    private async Task StepUpAsync() =>
        (await _host.PostAsync("/" + AuthRoutes.StepUp, new { password = AuthTestHost.Password }, _cookie))
        .StatusCode.ShouldBe(HttpStatusCode.NoContent);

    private async Task<string?> ModelAsync()
    {
        var answer = await _host.GetAsync(Settings, _cookie);
        return JsonDocument.Parse(await answer.Content.ReadAsStringAsync()).RootElement.GetProperty("recognitionModel").GetString();
    }

    private static void ShouldAskForFreshSignIn(HttpResponseMessage answer)
    {
        answer.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        answer.Headers.GetValues(KcFreshSignIn.HeaderName).ShouldBe([KcFreshSignIn.HeaderValue]);
    }
}
