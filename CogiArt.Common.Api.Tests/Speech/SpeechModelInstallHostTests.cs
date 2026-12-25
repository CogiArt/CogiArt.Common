// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Text;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Speech.Install;
using CogiArt.Common.Api.Speech.Settings;
using CogiArt.Common.Api.Speech.Status;
using CogiArt.Common.Api.Speech.Stt;
using CogiArt.Common.Api.Tests.Api;
using CogiArt.Common.Api.Tests.Integration;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Speech;

/// <summary>
/// The speech area brings its installer: with the area on the background installation is registered (once, as a hosted service, so a
/// headless host installs too), without it nothing of it is. A started host installs the missing models on the configured service at
/// once (a host that runs against a speech service which already has every model posts nothing), and the state of the status and
/// voice routes follows.
/// </summary>
[TestFixture]
[NonParallelizable]
public class SpeechModelInstallHostTests
{
    private const string HostInstallKey = "admin-key-host-4e";
    private const string HostApiKey = "client-key-host-7a";

    private static readonly TimeSpan WaitLimit = TimeSpan.FromSeconds(10);

    [SetUp]
    public Task SetUp() => TestDatabase.ResetAsync();

    [Test]
    public void The_speech_area_registers_its_installer_once()
    {
        var services = new ServiceCollection().AddCogiArtCommon<TestDbContext>(_ => { });

        services.Count(descriptor => descriptor.ServiceType == typeof(IHostedService)
            && descriptor.ImplementationType == typeof(SpeechModelInstallService)).ShouldBe(1);
        services.Single(descriptor => descriptor.ServiceType == typeof(SpeechModelInstallTrigger)).Lifetime.ShouldBe(ServiceLifetime.Singleton);
        services.Single(descriptor => descriptor.ServiceType == typeof(SpeechModelInstaller)).Lifetime.ShouldBe(ServiceLifetime.Scoped);
    }

    [Test]
    public void Without_the_speech_area_nothing_of_the_installer_is_registered()
    {
        var services = new ServiceCollection().AddCogiArtCommon<PreferencesOnlyTestDbContext>(options => options.Speech.Enabled = false);

        services.ShouldNotContain(descriptor => descriptor.ImplementationType == typeof(SpeechModelInstallService));
        services.ShouldNotContain(descriptor => descriptor.ServiceType == typeof(SpeechModelInstaller));
    }

    [Test]
    public async Task A_started_host_without_an_install_key_that_the_service_refuses_posts_once_without_a_key_and_needs_the_admin_key()
    {
        var stt = new FakeLocalSttService((request, _) => Task.FromResult(request.Method == HttpMethod.Post
            ? new HttpResponseMessage(HttpStatusCode.Unauthorized)
            : new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{\"data\":[]}", Encoding.UTF8, "application/json") }));

        await using var host = await TestHost.StartSpeechAsync(
            speech => (speech.ApiKey, speech.AutoInstallModels) = (HostApiKey, true),
            services => services.WithModelInstaller().AddHttpClient(LocalSttContract.HttpClientName).ConfigurePrimaryHttpMessageHandler(() => stt));
        var status = host.Services.GetRequiredService<SpeechModelInstallStatus>();
        await WaitForAsync(status, SpeechModelInstallState.NeedsAdminKey);

        var posts = stt.Requests.Where(request => request.Method == HttpMethod.Post).ToList();
        posts.Count.ShouldBe(1);
        posts.ShouldAllBe(request => request.Authorization == null);
    }

    [Test]
    public async Task A_started_host_without_an_install_key_installs_on_a_keyless_service_and_reaches_ready()
    {
        var stt = InstallingService();

        await using var host = await TestHost.StartSpeechAsync(
            speech => (speech.ApiKey, speech.AutoInstallModels) = (HostApiKey, true),
            services => services.WithModelInstaller().AddHttpClient(LocalSttContract.HttpClientName).ConfigurePrimaryHttpMessageHandler(() => stt));
        var status = host.Services.GetRequiredService<SpeechModelInstallStatus>();
        await WaitForAsync(status, SpeechModelInstallState.Ready);

        var posts = stt.Requests.Where(request => request.Method == HttpMethod.Post).ToList();
        posts.Select(request => request.Uri.AbsolutePath)
            .ShouldBe(["/v1/models/" + SpeechModelIds.Recognition, "/v1/models/" + SpeechModelIds.Voice]);
        posts.ShouldAllBe(request => request.Authorization == null);
        stt.Requests.Where(request => request.Method == HttpMethod.Get).ShouldAllBe(request => request.Authorization == "Bearer " + HostApiKey);
    }

    [Test]
    public async Task A_started_host_installs_the_missing_models_and_reaches_ready()
    {
        var stt = InstallingService();

        await using var host = await TestHost.StartSpeechAsync(
            speech => (speech.InstallKey, speech.AutoInstallModels) = (HostInstallKey, true),
            services => services.WithModelInstaller().AddHttpClient(LocalSttContract.HttpClientName).ConfigurePrimaryHttpMessageHandler(() => stt));
        var status = host.Services.GetRequiredService<SpeechModelInstallStatus>();
        await WaitForAsync(status, SpeechModelInstallState.Ready);

        stt.Requests.Where(request => request.Method == HttpMethod.Post).Select(request => request.Uri.AbsolutePath)
            .ShouldBe(["/v1/models/" + SpeechModelIds.Recognition, "/v1/models/" + SpeechModelIds.Voice]);
        stt.Requests.Where(request => request.Method == HttpMethod.Post).ShouldAllBe(request => request.Authorization == "Bearer " + HostInstallKey);
        status.StateOf(SpeechModelIds.Recognition).ShouldBe(SpeechModelInstallState.Ready);
        string.Join(Environment.NewLine, host.Logs.AllText).ShouldNotContain(HostInstallKey);
        host.Logs.Messages.Count(message => message.StartsWith("Speech model install: ", StringComparison.Ordinal)).ShouldBe(2);
        string.Join(Environment.NewLine, host.Logs.AllText).ShouldNotContain(TestHost.TestSpeechServiceUrl);
    }

    private static FakeLocalSttService InstallingService()
    {
        var models = new HashSet<string>(StringComparer.Ordinal);
        return new FakeLocalSttService((request, _) =>
        {
            lock (models)
            {
                if (request.Method == HttpMethod.Post)
                {
                    models.Add(Uri.UnescapeDataString(request.Uri.Segments[^1]));
                    return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Created));
                }

                var data = string.Join(',', models.Select(id => $"{{\"id\":\"{id}\"}}"));
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent($"{{\"data\":[{data}]}}", Encoding.UTF8, "application/json"),
                });
            }
        });
    }

    private static async Task WaitForAsync(SpeechModelInstallStatus status, SpeechModelInstallState state)
    {
        using var limit = new CancellationTokenSource(WaitLimit);
        while (status.Current != state)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(10), limit.Token);
        }
    }
}
