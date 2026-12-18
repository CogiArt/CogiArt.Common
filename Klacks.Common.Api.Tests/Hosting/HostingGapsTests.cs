// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using Klacks.Common.Api.Hosting;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Shouldly;

namespace Klacks.Common.Api.Tests.Hosting;

/// <summary>
/// The hosting gaps G1-G3 of the local mode: only the listed origins count as own (G1, <see cref="KcHostingOptions.ExplicitOwnOriginsOnly"/>).
/// </summary>
[TestFixture]
public class HostingGapsTests
{
    private const string WritePath = "/write";
    private const string PublicName = "notes.example.org";
    private const string PublicHttpsOrigin = "https://notes.example.org";
    private const string SessionCookie = "session=1";

    [TestCase(true, "http://notes.example.org", HttpStatusCode.Forbidden)]
    [TestCase(true, "http://localhost", HttpStatusCode.Forbidden)]
    [TestCase(true, "http://127.0.0.1", HttpStatusCode.Forbidden)]
    [TestCase(true, PublicHttpsOrigin, HttpStatusCode.OK)]
    [TestCase(false, "http://notes.example.org", HttpStatusCode.OK)]
    [TestCase(false, "http://localhost", HttpStatusCode.OK)]
    [TestCase(false, PublicHttpsOrigin, HttpStatusCode.OK)]
    public async Task G1_behind_a_tls_proxy_only_the_listed_origins_are_own_when_switched_on(
        bool explicitOnly, string origin, HttpStatusCode expected)
    {
        await using var app = await StartAsync(hosting =>
        {
            CompanyServerBehindProxy(hosting);
            hosting.ExplicitOwnOriginsOnly = explicitOnly;
        });

        (await SendAsync(app, PublicName, origin, SessionCookie)).StatusCode.ShouldBe(expected);
    }

    [Test]
    public async Task G1_on_loopback_the_same_port_origin_is_own_only_when_listed()
    {
        await using (var unlisted = await StartAsync(hosting =>
        {
            hosting.ExplicitOwnOriginsOnly = true;
            hosting.AllowedCookieOrigins = ["http://localhost:4300"];
        }))
        {
            (await SendAsync(unlisted, "127.0.0.1:5180", "http://127.0.0.1:5180", SessionCookie)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
            (await SendAsync(unlisted, "127.0.0.1:5180", "http://localhost:4300", SessionCookie)).StatusCode.ShouldBe(HttpStatusCode.OK);
        }

        await using var listed = await StartAsync(hosting =>
        {
            hosting.ExplicitOwnOriginsOnly = true;
            hosting.AllowedCookieOrigins = ["http://127.0.0.1:5180"];
        });
        (await SendAsync(listed, "127.0.0.1:5180", "http://127.0.0.1:5180", SessionCookie)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task G1_without_a_cookie_allowed_origin_the_switch_stops_the_start()
    {
        var failure = await Should.ThrowAsync<InvalidOperationException>(() => StartAsync(hosting => hosting.ExplicitOwnOriginsOnly = true));

        failure.Message.ShouldContain(KcHostingConfigurationCheck.ExplicitOwnOriginsProblem);
    }

    [Test]
    public async Task G1_with_tauri_origins_alone_the_switch_starts()
    {
        await using var app = await StartAsync(hosting =>
        {
            hosting.ExplicitOwnOriginsOnly = true;
            hosting.AllowTauriOrigins = true;
        });

        (await SendAsync(app, "127.0.0.1:5180", "tauri://localhost", SessionCookie)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task G1_the_server_mode_ignores_the_switch()
    {
        await using var host = await ServerModeHost.StartAsync(
            map: web => web.MapPost(WritePath, () => "ok"),
            hosting: hosting => hosting.ExplicitOwnOriginsOnly = true);
        var request = new HttpRequestMessage(HttpMethod.Post, WritePath);
        request.Headers.TryAddWithoutValidation("Origin", ServerModeHost.PublicOrigin);
        request.Headers.TryAddWithoutValidation("Cookie", SessionCookie);

        (await ServerPipelineTests.PublicClient(host).SendAsync(request)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    private static void CompanyServerBehindProxy(KcHostingOptions hosting)
    {
        hosting.AllowLanAccess = true;
        hosting.LanHosts = [PublicName];
        hosting.AllowedCookieOrigins = [PublicHttpsOrigin];
        hosting.OriginRuleCookieNames = ["session"];
    }

    private static Task<WebApplication> StartAsync(Action<KcHostingOptions> hosting) =>
        HostingStartCheckTests.StartWebAsync(hosting, pipeline: app => app.MapMethods(WritePath, ["GET", "POST"], () => "ok"));

    private static Task<HttpResponseMessage> SendAsync(WebApplication app, string host, string? origin, string? cookie = null)
    {
        var client = app.GetTestClient();
        client.BaseAddress = new Uri($"http://{host}/");
        var request = new HttpRequestMessage(HttpMethod.Post, WritePath);
        if (origin is not null)
        {
            request.Headers.TryAddWithoutValidation("Origin", origin);
        }

        request.Headers.TryAddWithoutValidation("Sec-Fetch-Site", "same-origin");
        if (cookie is not null)
        {
            request.Headers.TryAddWithoutValidation("Cookie", cookie);
        }

        return client.SendAsync(request);
    }
}
