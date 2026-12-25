// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Text.Json;
using CogiArt.Common.Api.Auth;
using CogiArt.Common.Api.Auth.Endpoints;
using CogiArt.Common.Api.Core;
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
/// With the library's Auth area, choosing a cloud speech model and agreeing to a cloud service need a fresh sign-in; other speech
/// settings, a local model, switching off and withdrawing do not.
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

    private static readonly CloudSpeechModel Cloud = CloudSpeechModels.All[0];
    private static readonly object ChoosesCloud = new { engine = "LocalStt", recognitionModel = Cloud.Id, recognitionHost = Host };
    private static readonly object Moved = new { kind = "recognition", host = MovedHost };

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
            },
            map: app => app.MapCogiArtCommonSpeech((endpoint, _) => endpoint.RequireScheme(KcAuthOptions.DefaultSchemeName)),
            services: services => services.WithoutModelInstaller().AddSingleton<ICloudSpeechProviderSource>(_providers));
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
        (await _host.SendAsync(HttpMethod.Delete, Consent, new { kind = "recognition", host = Host }, _cookie))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);
        await ShouldSaveAsync(new { engine = "None", recognitionModel = Cloud.Id });
        await ShouldSaveAsync(new { engine = "LocalStt", recognitionModel = LocalModel });
    }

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
