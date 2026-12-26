// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Text.Json;
using CogiArt.Common.Api.Auth;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Llm;
using CogiArt.Common.Api.Tests.Api;
using CogiArt.Common.Api.Tests.Integration;
using CogiArt.Common.Api.Tests.Mcp;
using CogiArt.Common.Api.Tests.Testing;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Auth;

/// <summary>
/// With the library's Auth area, adding a provider, changing where its data goes (address or key) and switching one on the
/// internet on again need a fresh sign-in. Reading, switching off or a local one on, renaming, deleting and the default model do not.
/// </summary>
[TestFixture]
[NonParallelizable]
public class LlmProviderFreshSignInTests
{
    private const string Providers = "/" + LlmRoutes.Providers;
    private const string Provider = Providers + "/cloud";
    private const string Address = "https://ai.example.com/v1/";
    private static readonly DateTimeOffset Start = new(2026, 12, 23, 10, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan Later = TimeSpan.FromHours(1);

    private AuthTestHost? _host;
    private ManualTimeProvider _time = null!;

    [SetUp]
    public Task SetUp()
    {
        _time = new ManualTimeProvider(Start);
        return TestDatabase.ResetAsync();
    }

    [TearDown]
    public async Task TearDown()
    {
        if (_host is not null)
        {
            await _host.DisposeAsync();
            _host = null;
        }
    }

    [Test]
    public async Task A_fresh_session_adds_and_redirects_a_provider()
    {
        var host = await StartAsync();
        var cookie = await host.SetUpOwnerAsync();

        (await host.PostAsync(Providers, Create(), cookie)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await PutAsync(host, cookie, new { baseUrl = "https://other.example.com/v1/", apiKey = "key-two", isEnabled = true }))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await StoredAddressAsync(host, cookie)).ShouldBe("https://other.example.com/v1/");
    }

    [Test]
    public async Task An_older_session_cannot_add_a_provider()
    {
        var host = await StartAsync();
        var cookie = await host.SetUpOwnerAsync();
        _time.Advance(Later);

        ShouldAskForFreshSignIn(await host.PostAsync(Providers, Create(), cookie));
    }

    [TestCase("https://other.example.com/v1/", null)]
    [TestCase(Address + "other", null)]
    [TestCase(Address, "key-two")]
    public async Task An_older_session_cannot_change_address_or_key(string address, string? apiKey)
    {
        var host = await StartAsync();
        var cookie = await AddedAsync(host);

        ShouldAskForFreshSignIn(await PutAsync(host, cookie, new { baseUrl = address, apiKey, isEnabled = true }));
        (await StoredAddressAsync(host, cookie)).ShouldBe(Address);
    }

    [Test]
    public async Task An_older_session_still_switches_off_renames_and_deletes()
    {
        var host = await StartAsync();
        var cookie = await AddedAsync(host);

        (await PutAsync(host, cookie, new { providerName = "Renamed", baseUrl = Address.TrimEnd('/'), priority = 7, isEnabled = false }))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await host.SendAsync(HttpMethod.Delete, Provider, cookie: cookie)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Test]
    public async Task Switching_a_provider_on_the_internet_on_again_needs_a_fresh_sign_in()
    {
        var host = await StartAsync();
        var cookie = await AddedAsync(host);
        (await PutAsync(host, cookie, new { isEnabled = false })).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        ShouldAskForFreshSignIn(await PutAsync(host, cookie, new { isEnabled = true }));
        (await StoredAsync(host, cookie)).GetProperty("isEnabled").GetBoolean().ShouldBeFalse();

        (await host.PostAsync("/api/session/step-up", new { password = AuthTestHost.Password }, cookie)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await PutAsync(host, cookie, new { isEnabled = true })).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        _time.Advance(Later);
        (await PutAsync(host, cookie, new { isEnabled = true, priority = 2 })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Test]
    public async Task A_step_up_lets_the_same_request_through()
    {
        var host = await StartAsync();
        var cookie = await AddedAsync(host);
        var change = new { baseUrl = "https://other.example.com/v1/", apiKey = "key-two", isEnabled = true };
        ShouldAskForFreshSignIn(await PutAsync(host, cookie, change));

        (await host.PostAsync("/api/session/step-up", new { password = AuthTestHost.Password }, cookie)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await PutAsync(host, cookie, change)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    private static object Create() => new
    {
        providerId = "cloud", providerName = "Cloud", apiKey = "key-one", requiresApiKey = true, baseUrl = Address, isEnabled = true,
        priority = 1,
    };

    private static Task<HttpResponseMessage> PutAsync(AuthTestHost host, string cookie, object change) =>
        host.SendAsync(HttpMethod.Put, Provider, change, cookie);

    private async Task<string> AddedAsync(AuthTestHost host)
    {
        var cookie = await host.SetUpOwnerAsync();
        (await host.PostAsync(Providers, Create(), cookie)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        _time.Advance(Later);
        return cookie;
    }

    private static async Task<string?> StoredAddressAsync(AuthTestHost host, string cookie) =>
        (await StoredAsync(host, cookie)).GetProperty("baseUrl").GetString();

    private static async Task<JsonElement> StoredAsync(AuthTestHost host, string cookie)
    {
        var listed = await host.GetAsync(Providers, cookie);
        return JsonDocument.Parse(await listed.Content.ReadAsStringAsync()).RootElement[0];
    }

    private static void ShouldAskForFreshSignIn(HttpResponseMessage answer)
    {
        answer.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        answer.Headers.GetValues(KcFreshSignIn.HeaderName).ShouldBe([KcFreshSignIn.HeaderValue]);
    }

    private async Task<AuthTestHost> StartAsync() =>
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
            map: app => app.MapCogiArtCommonLlm((endpoint, _) => endpoint.RequireScheme(KcAuthOptions.DefaultSchemeName)),
            services: services => services.WithoutModelInstaller());
}
