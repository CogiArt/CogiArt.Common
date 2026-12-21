// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Hosting;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Hosting;

/// <summary>
/// The Origin rule of the server mode: writes with a foreign, repeated or <c>null</c> Origin, a cross-site or same-site fetch, or a cookie
/// without Origin and without <c>Sec-Fetch-Site: same-origin</c> are 403; the public origin (any case), a same-origin fetch with a cookie
/// and a write with neither cookie nor Origin pass; reads are never checked; exempt paths match exactly; the MCP route is exempt only
/// with the MCP area on; the local mode checks nothing only when its rule is switched off (its rule: <see cref="LocalModeTests"/>).
/// </summary>
[TestFixture]
public class OriginRuleTests
{
    private const string WritePath = "/write";
    private const string BearerPath = "/bearer";
    private const string Cookie = "Cookie";
    private const string Origin = "Origin";
    private const string FetchSite = "Sec-Fetch-Site";

    [TestCase("POST", null, null, null, HttpStatusCode.OK)]
    [TestCase("POST", ServerModeHost.PublicOrigin, null, "s=1", HttpStatusCode.OK)]
    [TestCase("PUT", "https://APP.example.org", "same-origin", "s=1", HttpStatusCode.OK)]
    [TestCase("DELETE", null, "same-origin", "s=1", HttpStatusCode.OK)]
    [TestCase("PATCH", "https://evil.example", null, null, HttpStatusCode.Forbidden)]
    [TestCase("POST", "https://other.example.org", null, "s=1", HttpStatusCode.Forbidden)]
    [TestCase("POST", "null", null, null, HttpStatusCode.Forbidden)]
    [TestCase("POST", "http://app.example.org", null, null, HttpStatusCode.Forbidden)]
    [TestCase("POST", "https://app.example.org:8443", null, null, HttpStatusCode.Forbidden)]
    [TestCase("POST", null, null, "s=1", HttpStatusCode.Forbidden)]
    [TestCase("POST", null, "none", "s=1", HttpStatusCode.Forbidden)]
    [TestCase("POST", ServerModeHost.PublicOrigin, "cross-site", null, HttpStatusCode.Forbidden)]
    [TestCase("POST", null, "same-site", null, HttpStatusCode.Forbidden)]
    [TestCase("GET", "https://evil.example", "cross-site", "s=1", HttpStatusCode.OK)]
    [TestCase("HEAD", null, null, "s=1", HttpStatusCode.OK)]
    public async Task Writes_need_the_public_origin_or_a_same_origin_fetch(
        string method, string? origin, string? fetchSite, string? cookie, HttpStatusCode expected)
    {
        await using var host = await StartAsync();

        var answer = await SendAsync(host, method, WritePath, origin, fetchSite, cookie);

        answer.StatusCode.ShouldBe(expected);
        if (expected == HttpStatusCode.Forbidden)
        {
            (await answer.Content.ReadAsStringAsync()).ShouldBeEmpty();
        }
    }

    [TestCase("__cf_bm=abc", HttpStatusCode.OK)]
    [TestCase("__cf_bm=abc; theme=dark", HttpStatusCode.OK)]
    [TestCase("__Host-session=1", HttpStatusCode.Forbidden)]
    [TestCase("session=1", HttpStatusCode.Forbidden)]
    [TestCase("__cf_bm=abc; __Host-session=1", HttpStatusCode.Forbidden)]
    [TestCase("__Host-app_webauthn=1", HttpStatusCode.Forbidden)]
    [TestCase("__Host-sessionx=1", HttpStatusCode.OK)]
    public async Task Without_origin_only_the_apps_own_cookies_count(string cookie, HttpStatusCode expected)
    {
        await using var host = await StartAsync(["session", "__Host-app_webauthn"]);
        var request = new HttpRequestMessage(HttpMethod.Post, WritePath);
        request.Headers.TryAddWithoutValidation("Authorization", "Bearer probe-token");
        request.Headers.TryAddWithoutValidation(Cookie, cookie);

        (await ServerPipelineTests.PublicClient(host).SendAsync(request)).StatusCode.ShouldBe(expected);
    }

    [TestCase("GET", "https://evil.example", null, HttpStatusCode.Forbidden)]
    [TestCase("GET", null, "s=1", HttpStatusCode.Forbidden)]
    [TestCase("GET", ServerModeHost.PublicOrigin, "s=1", HttpStatusCode.OK)]
    [TestCase("OPTIONS", "https://evil.example", null, HttpStatusCode.Forbidden)]
    [TestCase("GET", null, null, HttpStatusCode.OK)]
    public async Task A_websocket_upgrade_is_checked_whatever_its_method(string method, string? origin, string? cookie, HttpStatusCode expected)
    {
        await using var host = await StartAsync();
        var request = new HttpRequestMessage(new HttpMethod(method), WritePath);
        request.Headers.TryAddWithoutValidation("Upgrade", "websocket");
        request.Headers.TryAddWithoutValidation("Connection", "Upgrade");
        if (origin is not null)
        {
            request.Headers.TryAddWithoutValidation(Origin, origin);
        }

        if (cookie is not null)
        {
            request.Headers.TryAddWithoutValidation(Cookie, cookie);
        }

        (await ServerPipelineTests.PublicClient(host).SendAsync(request)).StatusCode.ShouldBe(expected);
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task Without_declared_cookie_names_every_cookie_counts(bool blankEntry)
    {
        await using var host = await StartAsync(blankEntry ? [" ", ""] : null);

        (await SendAsync(host, "POST", WritePath, null, null, "__cf_bm=abc")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task A_repeated_origin_header_is_refused()
    {
        await using var host = await StartAsync();
        var request = new HttpRequestMessage(HttpMethod.Post, WritePath);
        request.Headers.TryAddWithoutValidation(Origin, [ServerModeHost.PublicOrigin, ServerModeHost.PublicOrigin]);

        (await ServerPipelineTests.PublicClient(host).SendAsync(request)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [TestCase(BearerPath, HttpStatusCode.OK)]
    [TestCase(BearerPath + "/", HttpStatusCode.Forbidden)]
    [TestCase("/BEARER", HttpStatusCode.Forbidden)]
    public async Task Exempt_paths_match_exactly(string path, HttpStatusCode expected)
    {
        await using var host = await StartAsync();

        (await SendAsync(host, "POST", path, "https://evil.example", "cross-site", "s=1")).StatusCode.ShouldBe(expected);
    }

    [Test]
    public void The_mcp_route_is_exempt_only_with_the_mcp_area_on()
    {
        var options = new CogiArtCommonOptions();
        options.Hosting.OriginRuleExemptPaths = [BearerPath];

        KcOriginRuleMiddleware.ExemptPaths(options).ShouldBe([BearerPath], ignoreOrder: true);
        options.Mcp.Enabled = true;
        options.Mcp.Route = "/tools/mcp";
        KcOriginRuleMiddleware.ExemptPaths(options).ShouldBe([BearerPath, "/tools/mcp"], ignoreOrder: true);
    }

    [Test]
    public async Task The_local_mode_checks_no_origin_when_its_rule_is_switched_off()
    {
        await using var app = await HostingStartCheckTests.StartWebAsync(
            hosting => hosting.LocalOriginRuleEnabled = false, pipeline: web => web.MapPost(WritePath, () => "ok"));
        var request = new HttpRequestMessage(HttpMethod.Post, WritePath);
        request.Headers.TryAddWithoutValidation(Origin, "https://evil.example");
        request.Headers.TryAddWithoutValidation(FetchSite, "cross-site");
        request.Headers.TryAddWithoutValidation(Cookie, "s=1");

        (await app.GetTestClient().SendAsync(request)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    private static Task<ServerModeHost> StartAsync(IReadOnlyList<string>? cookieNames = null) =>
        ServerModeHost.StartAsync(
            map: app =>
            {
                app.MapMethods(WritePath, ["GET", "HEAD", "POST", "PUT", "PATCH", "DELETE"], () => "ok");
                app.MapPost(BearerPath, () => "ok");
            },
            hosting: hosting =>
            {
                hosting.OriginRuleExemptPaths = [BearerPath];
                hosting.OriginRuleCookieNames = cookieNames ?? [];
            });

    private static Task<HttpResponseMessage> SendAsync(
        ServerModeHost host, string method, string path, string? origin, string? fetchSite, string? cookie)
    {
        var request = new HttpRequestMessage(new HttpMethod(method), path);
        if (origin is not null)
        {
            request.Headers.TryAddWithoutValidation(Origin, origin);
        }

        if (fetchSite is not null)
        {
            request.Headers.TryAddWithoutValidation(FetchSite, fetchSite);
        }

        if (cookie is not null)
        {
            request.Headers.TryAddWithoutValidation(Cookie, cookie);
        }

        return ServerPipelineTests.PublicClient(host).SendAsync(request);
    }
}
