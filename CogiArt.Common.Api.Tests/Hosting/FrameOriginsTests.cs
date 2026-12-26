// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using CogiArt.Common.Api.Auth;
using CogiArt.Common.Api.Auth.Endpoints;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Hosting;
using CogiArt.Common.Api.Llm;
using CogiArt.Common.Api.Mcp;
using CogiArt.Common.Api.Mcp.Endpoints;
using CogiArt.Common.Api.Speech;
using CogiArt.Common.Api.Tests.Api;
using CogiArt.Common.Api.Tests.Auth;
using CogiArt.Common.Api.Tests.Integration;
using CogiArt.Common.Api.Tests.Mcp;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.AspNetCore.Http;
using Microsoft.Net.Http.Headers;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Hosting;

/// <summary>
/// <c>Hosting.FrameOrigins</c> over a real host in the local mode: ordinary writes pass from a frame origin, the steps of
/// <see cref="KcOwnPage"/> only from the app's own origin, right after a sign-in too; without frame origins nothing changes.
/// </summary>
[TestFixture]
[NonParallelizable]
public class FrameOriginsTests
{
    private const string Own = "http://localhost";
    private const string Frame = "http://localhost:5600";
    private const string FrameByAddress = "http://127.0.0.1:5600";
    private const string Listed = "https://notes.example.org";
    private const string Public = "https://app.example.org";
    private const string Providers = "/" + LlmRoutes.Providers;
    private const string Tokens = "/" + McpRoutes.Tokens;

    private static readonly object Provider = new
    {
        providerId = "cloud", providerName = "Cloud", apiKey = "key-one", requiresApiKey = true, baseUrl = "https://ai.example.com/v1/",
        isEnabled = false, priority = 1,
    };

    private readonly ManualTimeProvider _time = new(new DateTimeOffset(2026, 12, 25, 10, 0, 0, TimeSpan.Zero));
    private AuthTestHost? _host;

    [SetUp]
    public Task SetUp() => TestDatabase.ResetAsync();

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
    public async Task An_ordinary_write_passes_from_the_frame_and_from_the_own_page()
    {
        var cookie = await StartSignedInAsync([Frame]);
        var body = new { providerName = "Renamed", isEnabled = false };
        (await SendAsync(HttpMethod.Post, Providers, Provider, Own, cookie)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await SendAsync(HttpMethod.Put, Providers + "/cloud", body, Frame, cookie)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await SendAsync(HttpMethod.Put, Providers + "/cloud", body, Own, cookie)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Test]
    public async Task Taking_a_stored_key_or_token_away_is_done_on_the_own_page_without_a_password()
    {
        var cookie = await StartSignedInAsync([Frame]);
        (await SendAsync(HttpMethod.Post, Providers, Provider, Own, cookie)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var local = new { providerId = "local", providerName = "Local", requiresApiKey = false, baseUrl = "http://localhost:11434/v1/", isEnabled = true, priority = 2 };
        (await SendAsync(HttpMethod.Post, Providers, local, Own, cookie)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await SendAsync(HttpMethod.Put, Providers + "/local", new { isEnabled = false, requiresApiKey = false }, Frame, cookie))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);

        ShouldNameTheOwnPage(await SendAsync(HttpMethod.Put, Providers + "/cloud", new { isEnabled = false, clearApiKey = true }, Frame, cookie));
        ShouldNameTheOwnPage(await SendAsync(HttpMethod.Put, Providers + "/cloud", new { isEnabled = false, requiresApiKey = false }, Frame, cookie));
        foreach (var path in new[] { Providers + "/cloud", Providers + "/local", Tokens + "/" + Guid.NewGuid() })
        {
            ShouldNameTheOwnPage(await SendAsync(HttpMethod.Delete, path, null, Frame, cookie));
        }

        _time.Advance(TimeSpan.FromHours(1));
        (await SendAsync(HttpMethod.Put, Providers + "/cloud", new { isEnabled = false, clearApiKey = true }, Own, cookie))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await SendAsync(HttpMethod.Delete, Providers + "/cloud", null, Own, cookie)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await SendAsync(HttpMethod.Delete, Providers + "/local", null, Own, cookie)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [TestCase(Frame)]
    [TestCase(null)]
    public async Task A_step_with_a_fresh_sign_in_is_done_on_the_own_page(string? origin)
    {
        var cookie = await StartSignedInAsync([Frame]);

        ShouldNameTheOwnPage(await SendAsync(HttpMethod.Post, Providers, Provider, origin, cookie));
        ShouldNameTheOwnPage(await SendAsync(HttpMethod.Post, Tokens, new { label = "tool" }, origin, cookie));
        (await SendAsync(HttpMethod.Post, Providers, Provider, Own, cookie)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await SendAsync(HttpMethod.Post, Tokens, new { label = "tool" }, Own, cookie)).IsSuccessStatusCode.ShouldBeTrue();
    }

    [Test]
    public async Task Switching_a_provider_on_and_agreeing_to_a_cloud_service_are_done_on_the_own_page()
    {
        var cookie = await StartSignedInAsync([Frame]);
        (await SendAsync(HttpMethod.Post, Providers, Provider, Own, cookie)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await SendAsync(HttpMethod.Put, Providers + "/cloud", new { isEnabled = false }, Frame, cookie)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        ShouldNameTheOwnPage(await SendAsync(HttpMethod.Put, Providers + "/cloud", new { isEnabled = true }, Frame, cookie));
        ShouldNameTheOwnPage(await SendAsync(
            HttpMethod.Post, "/" + SpeechRoutes.CloudConsent, new { kind = "recognition", host = "ai.example.com" }, Frame, cookie));
        (await SendAsync(HttpMethod.Put, Providers + "/cloud", new { isEnabled = true }, Own, cookie)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Test]
    public async Task Changing_between_two_enabled_providers_is_an_ordinary_write()
    {
        var cookie = await StartWithTwoProvidersAsync();

        foreach (var model in new[] { "other-model", "cloud-model" })
        {
            (await SendAsync(HttpMethod.Put, DefaultOf(model), new { }, Frame, cookie)).StatusCode.ShouldBe(HttpStatusCode.NoContent, model);
        }
    }

    [Test]
    public async Task Adding_switching_on_or_redirecting_a_provider_is_done_on_the_own_page()
    {
        var cookie = await StartWithTwoProvidersAsync();
        (await SendAsync(HttpMethod.Put, Providers + "/other", new { isEnabled = false }, Frame, cookie)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        ShouldNameTheOwnPage(await SendAsync(HttpMethod.Post, Providers, ProviderOf("third"), Frame, cookie));
        ShouldNameTheOwnPage(await SendAsync(HttpMethod.Put, Providers + "/other", new { isEnabled = true }, Frame, cookie));
        ShouldNameTheOwnPage(await SendAsync(
            HttpMethod.Put, Providers + "/cloud", new { isEnabled = true, baseUrl = "https://elsewhere.example.com/v1/" }, Frame, cookie));
        ShouldNameTheOwnPage(await SendAsync(HttpMethod.Put, Providers + "/cloud", new { isEnabled = true, apiKey = "key-two" }, Frame, cookie));
        (await SendAsync(HttpMethod.Put, DefaultOf("other-model"), new { }, Frame, cookie)).StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [TestCase("/" + AuthRoutes.Login)]
    [TestCase("/" + AuthRoutes.StepUp)]
    [TestCase("/" + AuthRoutes.Password)]
    [TestCase("/" + AuthRoutes.SetupCode)]
    [TestCase("/" + AuthRoutes.Setup)]
    [TestCase("/" + AuthRoutes.SetupAuthenticator)]
    [TestCase("/" + AuthRoutes.TotpEnrolment)]
    [TestCase("/" + AuthRoutes.Totp)]
    [TestCase("/" + AuthRoutes.TotpDisable)]
    [TestCase("/" + AuthRoutes.RecoveryCodes)]
    public async Task Signing_in_and_every_entry_of_a_password_or_code_are_done_on_the_own_page(string path)
    {
        var cookie = await StartSignedInAsync([Frame]);
        var body = new
        {
            password = AuthTestHost.Password, currentPassword = AuthTestHost.Password, newPassword = "another long password", code = "000000",
        };

        ShouldNameTheOwnPage(await SendAsync(HttpMethod.Post, path, body, Frame, cookie));
        OwnPageNamed(await SendAsync(HttpMethod.Post, path, body, Own, cookie)).ShouldBeFalse();
    }

    [Test]
    public async Task Signing_out_and_the_session_state_work_from_the_frame()
    {
        var cookie = await StartSignedInAsync([Frame]);

        (await SendAsync(HttpMethod.Get, "/" + AuthRoutes.State, null, null, cookie)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await SendAsync(HttpMethod.Post, "/" + AuthRoutes.Logout, null, Frame, cookie)).IsSuccessStatusCode.ShouldBeTrue();
    }

    [Test]
    public async Task Without_frame_origins_nothing_is_asked_and_another_origin_is_refused_as_before()
    {
        var cookie = await StartSignedInAsync([]);

        (await SendAsync(HttpMethod.Post, Providers, Provider, null, cookie)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await SendAsync(HttpMethod.Put, Providers + "/cloud", new { isEnabled = true }, null, cookie)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await SendAsync(HttpMethod.Post, "/" + AuthRoutes.Login, new { password = AuthTestHost.Password }, null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var foreign = await SendAsync(HttpMethod.Post, Tokens, new { label = "tool" }, Frame, cookie);
        foreign.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        foreign.Headers.Contains(KcFreshSignIn.HeaderName).ShouldBeFalse();
    }

    [TestCase(Own, "localhost", true)]
    [TestCase("http://127.0.0.1", "localhost", true)]
    [TestCase(Listed, "localhost", true)]
    [TestCase(Frame, "localhost", false)]
    [TestCase(Frame, "localhost:5600", false)]
    [TestCase(FrameByAddress, "localhost:5600", false)]
    [TestCase("http://localhost:4300", "localhost", false)]
    [TestCase("null", "localhost", false)]
    [TestCase(null, "localhost", false)]
    public void The_local_mode_takes_its_own_origin_or_a_listed_page(string? origin, string host, bool own)
    {
        var hosting = new KcHostingOptions { FrameOrigins = [Frame], AllowedCookieOrigins = [Listed] };

        KcOriginRuleMiddleware.IsFromOwnPage(Request("http", host, origin), hosting).ShouldBe(own);
    }

    [TestCase(Public, true)]
    [TestCase("https://frame.example.org", false)]
    [TestCase(Listed, false)]
    [TestCase("http://app.example.org", false)]
    [TestCase(Public + "," + Public, false)]
    [TestCase(null, false)]
    public void The_server_mode_takes_the_public_origin_alone(string? origin, bool own)
    {
        var hosting = new KcHostingOptions
        {
            Mode = KcHostingMode.Server, PublicOrigin = Public, FrameOrigins = ["https://frame.example.org"], AllowedCookieOrigins = [Listed],
        };

        KcOriginRuleMiddleware.IsFromOwnPage(Request("https", "app.example.org", origin), hosting).ShouldBe(own);
    }

    [Test]
    public void Two_origin_headers_are_not_the_own_page()
    {
        var request = Request("http", "localhost", null);
        request.Headers.Origin = new[] { Own, Own };

        KcOriginRuleMiddleware.IsFromOwnPage(request, new KcHostingOptions { FrameOrigins = [Frame] }).ShouldBeFalse();
    }

    [TestCase("*")]
    [TestCase("chrome-extension://*")]
    [TestCase(Frame + "/app")]
    [TestCase(Listed)]
    [TestCase("http://localhost:4300")]
    public async Task A_malformed_frame_origin_or_one_of_another_list_stops_the_start(string origin)
    {
        var failure = await Should.ThrowAsync<InvalidOperationException>(() => HostingStartCheckTests.StartWebAsync(hosting =>
        {
            hosting.FrameOrigins = [origin];
            hosting.AllowedCookieOrigins = [Listed, "http://127.0.0.1:4300"];
        }));

        failure.Message.ShouldContain(KcHostingConfigurationCheck.FrameOriginsProblem);
    }

    private static HttpRequest Request(string scheme, string host, string? origin)
    {
        var request = new DefaultHttpContext().Request;
        request.Scheme = scheme;
        request.Host = new HostString(host);
        if (origin is not null)
        {
            request.Headers.Origin = origin;
        }

        return request;
    }

    private static bool OwnPageNamed(HttpResponseMessage answer) =>
        answer.Headers.TryGetValues(KcFreshSignIn.HeaderName, out var values) && values.Contains(KcFreshSignIn.OwnPageValue);

    private static void ShouldNameTheOwnPage(HttpResponseMessage answer)
    {
        answer.StatusCode.ShouldBe(HttpStatusCode.Forbidden, answer.RequestMessage?.RequestUri?.ToString());
        OwnPageNamed(answer).ShouldBeTrue(answer.ToString());
    }

    private Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, object? body, string? origin, string? cookie = null)
    {
        var request = new HttpRequestMessage(method, path) { Content = body is null ? null : JsonContent.Create(body) };
        request.Headers.Add("Sec-Fetch-Site", "same-origin");
        if (origin is not null)
        {
            request.Headers.Add(HeaderNames.Origin, origin);
        }

        if (cookie is not null)
        {
            request.Headers.Add(HeaderNames.Cookie, cookie);
        }

        return _host!.Client.SendAsync(request);
    }

    private static object ProviderOf(string id) => new
    {
        providerId = id, providerName = id, apiKey = "key-one", requiresApiKey = true, baseUrl = $"https://{id}.example.com/v1/",
        isEnabled = true, priority = 1,
    };

    private static string DefaultOf(string model) => "/" + LlmRoutes.ModelDefault.Replace("{modelId}", model, StringComparison.Ordinal);

    private async Task<string> StartWithTwoProvidersAsync()
    {
        var cookie = await StartSignedInAsync([Frame]);
        foreach (var id in new[] { "cloud", "other" })
        {
            (await SendAsync(HttpMethod.Post, Providers, ProviderOf(id), Own, cookie)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
            var model = new { modelId = id + "-model", modelName = id, apiModelId = id, providerId = id };
            var added = await SendAsync(HttpMethod.Post, "/" + LlmRoutes.Models, model, Own, cookie);
            added.StatusCode.ShouldBe(HttpStatusCode.NoContent, await added.Content.ReadAsStringAsync());
        }

        (await SendAsync(HttpMethod.Put, DefaultOf("cloud-model"), new { }, Own, cookie)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        return cookie;
    }

    private async Task<string> StartSignedInAsync(IReadOnlyList<string> frames)
    {
        _host = await AuthTestHost.StartAsync<AuthTestDbContext>(
            time: _time,
            common: options =>
            {
                options.Hosting.FrameOrigins = frames;
                options.Speech.Enabled = true;
                options.Speech.LocalSttUrl = TestHost.TestSpeechServiceUrl;
                options.Mcp.Enabled = true;
                KcMcpOptionsTests.Valid(options.Mcp);
                options.Llm.Enabled = true;
                options.Llm.SecretPurpose = TestHost.TestSecretPurpose;
            },
            map: app =>
            {
                app.MapCogiArtCommonLlm((endpoint, _) => endpoint.RequireScheme(KcAuthOptions.DefaultSchemeName));
                app.MapCogiArtCommonMcp(KcAuthOptions.DefaultSchemeName);
                app.MapCogiArtCommonSpeech((endpoint, _) => endpoint.RequireScheme(KcAuthOptions.DefaultSchemeName));
            },
            services: services => services.WithoutModelInstaller());
        var setup = await SendAsync(HttpMethod.Post, "/" + AuthRoutes.Setup, new { password = AuthTestHost.Password }, Own);
        setup.IsSuccessStatusCode.ShouldBeTrue(setup.ToString());
        return AuthTestHost.SessionCookie(setup);
    }
}
