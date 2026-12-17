// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using Klacks.Common.Api.Speech;
using Klacks.Common.Api.Speech.Install;
using Klacks.Common.Api.Speech.Settings;
using Klacks.Common.Api.Speech.Stt;
using Klacks.Common.Api.Tests.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;

namespace Klacks.Common.Api.Tests.Speech;

/// <summary>
/// The installation key through the real handler chain of the speech client (least privilege): a model installation carries only
/// <see cref="KcSpeechOptions.InstallKey"/>, every other call only <see cref="KcSpeechOptions.ApiKey"/>; without an installation key
/// nothing is posted (never a fallback to the api key) and the outcome is "not allowed".
/// </summary>
[TestFixture]
public class LocalSttInstallKeyTests
{
    private const string ServiceUrl = "http://127.0.0.1:5095/";
    private const string ApiKey = "client-key-1f2e";
    private const string InstallKey = "admin-key-9c8d";

    [Test]
    public async Task An_installation_carries_the_install_key_and_not_the_api_key()
    {
        var (client, service) = ClientWith(new KcSpeechOptions { LocalSttUrl = ServiceUrl, ApiKey = ApiKey, InstallKey = InstallKey });

        (await client.InstallAsync(ServiceUrl, SpeechModelIds.Voice, CancellationToken.None)).ShouldBe(SpeechModelInstallOutcome.Installed);

        service.Requests.Single().Authorization.ShouldBe("Bearer " + InstallKey);
    }

    [Test]
    public async Task Listing_and_health_carry_the_api_key_and_never_the_install_key()
    {
        var (client, service) = ClientWith(new KcSpeechOptions { LocalSttUrl = ServiceUrl, ApiKey = ApiKey, InstallKey = InstallKey });

        await client.CheckHealthAsync(ServiceUrl, CancellationToken.None);
        await client.ListInstalledAsync(ServiceUrl, CancellationToken.None);

        service.Requests.Count.ShouldBe(2);
        service.Requests.ShouldAllBe(request => request.Authorization == "Bearer " + ApiKey);
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("  ")]
    public async Task Without_an_install_key_nothing_is_posted_and_the_api_key_is_never_used_for_it(string? installKey)
    {
        var (client, service) = ClientWith(new KcSpeechOptions { LocalSttUrl = ServiceUrl, ApiKey = ApiKey, InstallKey = installKey });

        (await client.InstallAsync(ServiceUrl, SpeechModelIds.Voice, CancellationToken.None)).ShouldBe(SpeechModelInstallOutcome.NotAllowed);

        service.Requests.ShouldBeEmpty();
    }

    private static (LocalSttClient Client, FakeLocalSttService Service) ClientWith(KcSpeechOptions options)
    {
        var service = new FakeLocalSttService((captured, _) => Task.FromResult(
            captured.Uri.AbsolutePath.EndsWith("/v1/models", StringComparison.Ordinal)
                ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{\"data\":[]}") }
                : new HttpResponseMessage(HttpStatusCode.OK)));
        var services = new ServiceCollection();
        services.AddSingleton(TestSpeechTarget.Options(options));
        services.AddLocalSttHttpClient();
        services.AddHttpClient(LocalSttContract.HttpClientName).ConfigurePrimaryHttpMessageHandler(() => service);
        var provider = services.BuildServiceProvider();
        return (new LocalSttClient(provider.GetRequiredService<IHttpClientFactory>(), NullLogger<LocalSttClient>.Instance, TimeProvider.System), service);
    }
}
