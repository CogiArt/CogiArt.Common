// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using CogiArt.Common.Api.Hosting;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Hosting;

/// <summary>
/// Extra origins and the app's cookies, in both modes: an <c>AllowedOrigins</c> entry (e.g. every browser extension) only lets writes
/// through that carry none of the app's own cookies (a device bearer token sent with <c>credentials: 'omit'</c>); a write from such an
/// origin that carries an app cookie (or, without declared names, any cookie) is refused, also as a WebSocket upgrade, unless its origin
/// is listed in <c>AllowedCookieOrigins</c> (exact origins only; the extension wildcards stop the start there). Tauri origins stay
/// cookie-allowed: they are the app's own window behind an explicit switch.
/// </summary>
[TestFixture]
public class AllowedCookieOriginsTests
{
    private const string WritePath = "/api/device/entries/7";
    private const string LocalBase = "http://127.0.0.1:5180/";
    private const string ChromeExtension = "chrome-extension://abcdefghijklmnopabcdefghijklmnop";
    private const string DevServer = "http://localhost:4300";
    private const string AppCookie = "session=1";
    private const string CdnCookie = "__cf_bm=abc";

    [TestCase(false)]
    [TestCase(true)]
    public async Task An_allowed_extension_writes_with_a_bearer_token_and_no_cookie(bool server)
    {
        (await WriteAsync(server, ExtensionsAllowed, ChromeExtension, cookie: null)).ShouldBe(HttpStatusCode.OK);
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task An_allowed_extension_write_that_carries_the_app_cookie_is_refused(bool server)
    {
        (await WriteAsync(server, ExtensionsAllowed, ChromeExtension, AppCookie)).ShouldBe(HttpStatusCode.Forbidden);
        (await WriteAsync(server, ExtensionsAllowed, ChromeExtension, "__Host-session=1")).ShouldBe(HttpStatusCode.Forbidden);
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task A_stray_cookie_counts_only_without_declared_cookie_names(bool server)
    {
        (await WriteAsync(server, ExtensionsAllowed, ChromeExtension, CdnCookie)).ShouldBe(HttpStatusCode.OK);
        (await WriteAsync(server, hosting =>
        {
            ExtensionsAllowed(hosting);
            hosting.OriginRuleCookieNames = [];
        }, ChromeExtension, CdnCookie)).ShouldBe(HttpStatusCode.Forbidden);
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task A_cookie_allowed_origin_writes_with_the_app_cookie(bool server)
    {
        void CookieAllowed(KcHostingOptions hosting)
        {
            ExtensionsAllowed(hosting);
            hosting.AllowedCookieOrigins = [DevServer];
        }

        (await WriteAsync(server, CookieAllowed, DevServer, AppCookie)).ShouldBe(HttpStatusCode.OK);
        (await WriteAsync(server, CookieAllowed, DevServer, cookie: null)).ShouldBe(HttpStatusCode.OK);
        (await WriteAsync(server, CookieAllowed, ChromeExtension, AppCookie)).ShouldBe(HttpStatusCode.Forbidden);
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task An_extension_explicitly_cookie_allowed_writes_with_the_app_cookie_and_no_other_extension_does(bool server)
    {
        void CookieAllowed(KcHostingOptions hosting)
        {
            ExtensionsAllowed(hosting);
            hosting.AllowedCookieOrigins = [ChromeExtension];
        }

        (await WriteAsync(server, CookieAllowed, ChromeExtension, AppCookie)).ShouldBe(HttpStatusCode.OK);
        (await WriteAsync(server, CookieAllowed, "chrome-extension://ponmlkjihgfedcbaponmlkjihgfedcba", AppCookie))
            .ShouldBe(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task An_origin_only_in_allowed_origins_may_not_write_with_the_app_cookie()
    {
        (await WriteAsync(server: false, hosting =>
        {
            hosting.OriginRuleCookieNames = ["session"];
            hosting.AllowedOrigins = [DevServer];
        }, DevServer, AppCookie)).ShouldBe(HttpStatusCode.Forbidden);
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task A_websocket_upgrade_from_an_allowed_extension_with_the_app_cookie_is_refused(bool server)
    {
        (await WriteAsync(server, ExtensionsAllowed, ChromeExtension, AppCookie, HttpMethod.Get, upgrade: true)).ShouldBe(HttpStatusCode.Forbidden);
        (await WriteAsync(server, ExtensionsAllowed, ChromeExtension, cookie: null, HttpMethod.Get, upgrade: true)).ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task A_tauri_origin_stays_cookie_allowed()
    {
        (await WriteAsync(server: false, hosting =>
        {
            hosting.OriginRuleCookieNames = ["session"];
            hosting.AllowTauriOrigins = true;
        }, "tauri://localhost", AppCookie)).ShouldBe(HttpStatusCode.OK);
    }

    [TestCase("chrome-extension://*")]
    [TestCase("moz-extension://*")]
    [TestCase("*")]
    [TestCase("http://localhost:4300/app")]
    public async Task A_wildcard_or_malformed_cookie_allowed_origin_stops_the_start(string origin)
    {
        var failure = await Should.ThrowAsync<InvalidOperationException>(() =>
            HostingStartCheckTests.StartWebAsync(hosting => hosting.AllowedCookieOrigins = [origin]));

        failure.Message.ShouldContain(KcHostingConfigurationCheck.AllowedCookieOriginsProblem);
    }

    private static void ExtensionsAllowed(KcHostingOptions hosting)
    {
        hosting.OriginRuleCookieNames = ["session"];
        hosting.AllowedOrigins = [KcAllowedOrigins.ChromeExtensionWildcard, KcAllowedOrigins.FirefoxExtensionWildcard];
    }

    private static async Task<HttpStatusCode> WriteAsync(
        bool server, Action<KcHostingOptions> configure, string origin, string? cookie, HttpMethod? method = null, bool upgrade = false)
    {
        var request = new HttpRequestMessage(method ?? HttpMethod.Put, WritePath);
        request.Headers.TryAddWithoutValidation("Origin", origin);
        request.Headers.TryAddWithoutValidation("Sec-Fetch-Site", "cross-site");
        request.Headers.TryAddWithoutValidation("Authorization", "Bearer device-token");
        if (cookie is not null)
        {
            request.Headers.TryAddWithoutValidation("Cookie", cookie);
        }

        if (upgrade)
        {
            request.Headers.TryAddWithoutValidation("Upgrade", "websocket");
            request.Headers.TryAddWithoutValidation("Connection", "Upgrade");
        }

        if (server)
        {
            await using var host = await ServerModeHost.StartAsync(map: Map, hosting: configure);
            return (await ServerPipelineTests.PublicClient(host).SendAsync(request)).StatusCode;
        }

        await using var app = await HostingStartCheckTests.StartWebAsync(configure, pipeline: Map);
        var client = app.GetTestClient();
        client.BaseAddress = new Uri(LocalBase);
        return (await client.SendAsync(request)).StatusCode;
    }

    private static void Map(WebApplication app) => app.MapMethods(WritePath, ["GET", "PUT"], () => "ok");
}
