// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using CogiArt.Common.Api.Hosting;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.HostFiltering;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Hosting;

/// <summary>
/// The hosting gaps G1-G3 of the local mode: only the listed origins count as own (G1, <see cref="KcHostingOptions.ExplicitOwnOriginsOnly"/>),
/// a host list without this computer's names (G2, <see cref="KcHostingOptions.OmitLoopbackHosts"/>; the start still refuses a list that
/// is empty, holds a wildcard or gets a loopback name back), and with LAN access a loopback origin is own only on a loopback connection
/// (G3). Requests with a client address go through the test server directly, so the address is set before the library's steps.
/// </summary>
[TestFixture]
public class HostingGapsTests
{
    private const string WritePath = "/write";
    private const string PublicName = "notes.example.org";
    private const string PublicHttpsOrigin = "https://notes.example.org";
    private const string SessionCookie = "session=1";
    private const string LoopbackAddress = "127.0.0.1";
    private const string LanApiHost = "pc.lan:5180";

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

        (await SendFromAsync(app, PublicName, origin, LoopbackAddress)).ShouldBe(expected);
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
    public async Task G1_without_a_cookie_allowed_origin_the_switch_starts_with_a_warning()
    {
        var logs = new LogCapture();

        await using var app = await HostingStartCheckTests.StartWebAsync(
            hosting => hosting.ExplicitOwnOriginsOnly = true,
            logs: logs,
            pipeline: web => web.MapPost(WritePath, () => "ok"));

        logs.Messages.ShouldContain(KcHostingWarnings.ExplicitOwnOriginsWithoutCookieOriginWarning);
        (await SendAsync(app, "127.0.0.1:5180", "http://127.0.0.1:5180", SessionCookie)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task G1_with_a_cookie_allowed_origin_the_switch_does_not_warn()
    {
        var logs = new LogCapture();

        await using var app = await HostingStartCheckTests.StartWebAsync(
            hosting =>
            {
                hosting.ExplicitOwnOriginsOnly = true;
                hosting.AllowedCookieOrigins = ["http://localhost:4300"];
            },
            logs: logs);

        logs.Messages.ShouldNotContain(KcHostingWarnings.ExplicitOwnOriginsWithoutCookieOriginWarning);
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

    [TestCase(PublicName, false, HttpStatusCode.OK)]
    [TestCase("localhost:5180", false, HttpStatusCode.OK)]
    [TestCase("127.0.0.1", false, HttpStatusCode.OK)]
    [TestCase(PublicName, true, HttpStatusCode.OK)]
    [TestCase("localhost:5180", true, HttpStatusCode.BadRequest)]
    [TestCase("127.0.0.1", true, HttpStatusCode.BadRequest)]
    [TestCase("[::1]:5180", true, HttpStatusCode.BadRequest)]
    [TestCase("other.example.org", true, HttpStatusCode.BadRequest)]
    public async Task G2_without_the_loopback_names_the_host_filter_accepts_only_the_lan_hosts(string host, bool omit, HttpStatusCode expected)
    {
        await using var app = await StartAsync(hosting =>
        {
            CompanyServerBehindProxy(hosting);
            hosting.OmitLoopbackHosts = omit;
        });

        (await SendAsync(app, host, PublicHttpsOrigin, SessionCookie)).StatusCode.ShouldBe(expected);
    }

    [TestCase(false, HttpStatusCode.OK)]
    [TestCase(true, HttpStatusCode.Forbidden)]
    public async Task G2_without_the_loopback_names_a_loopback_origin_is_not_own(bool omit, HttpStatusCode expected)
    {
        await using var app = await StartAsync(hosting =>
        {
            CompanyServerBehindProxy(hosting);
            hosting.OmitLoopbackHosts = omit;
        });

        (await SendFromAsync(app, PublicName, "http://localhost", LoopbackAddress)).ShouldBe(expected);
        (await SendFromAsync(app, PublicName, "http://notes.example.org", LoopbackAddress)).ShouldBe(HttpStatusCode.OK);
    }

    [TestCase(false, PublicName)]
    [TestCase(true, null)]
    [TestCase(true, " ")]
    public async Task G2_without_lan_access_or_a_lan_host_the_switch_stops_the_start(bool lanAccess, string? lanHost)
    {
        var failure = await Should.ThrowAsync<InvalidOperationException>(() => StartAsync(
            hosting =>
            {
                hosting.OmitLoopbackHosts = true;
                hosting.AllowLanAccess = lanAccess;
                hosting.LanHosts = lanHost is null ? [] : [lanHost];
            },
            new() { ["AllowedHosts"] = "*" }));

        failure.Message.ShouldContain(KcHostingConfigurationCheck.OmitLoopbackHostsProblem);
    }

    [TestCase("localhost")]
    [TestCase("127.0.0.1")]
    [TestCase("*")]
    [TestCase("*.example.org")]
    [TestCase("other.example.org")]
    public async Task G2_a_host_filter_the_app_widens_again_stops_the_start(string extra)
    {
        var failure = await Should.ThrowAsync<InvalidOperationException>(() => StartAsync(
            OmittingCompanyServer,
            services: services => services.PostConfigure<HostFilteringOptions>(options => options.AllowedHosts = [.. options.AllowedHosts, extra])));

        failure.Message.ShouldContain(KcHostingConfigurationCheck.LocalResolvedAllowedHostsProblem);
    }

    [Test]
    public async Task G2_a_host_filter_the_app_empties_stops_the_start()
    {
        var failure = await Should.ThrowAsync<InvalidOperationException>(() => StartAsync(
            OmittingCompanyServer,
            services: services => services.PostConfigure<HostFilteringOptions>(options => options.AllowedHosts = [])));

        failure.Message.ShouldContain(KcHostingConfigurationCheck.LocalResolvedAllowedHostsProblem);
    }

    [Test]
    public async Task G2_a_host_filter_the_app_narrows_to_the_public_host_starts()
    {
        await using var app = await StartAsync(
            hosting =>
            {
                CompanyServerBehindProxy(hosting);
                hosting.LanHosts = [PublicName, "192.168.1.20"];
                hosting.OmitLoopbackHosts = true;
            },
            services: services => services.PostConfigure<HostFilteringOptions>(options => options.AllowedHosts = [PublicName]));

        (await SendAsync(app, PublicName, PublicHttpsOrigin, SessionCookie)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await SendAsync(app, "192.168.1.20", PublicHttpsOrigin, SessionCookie)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [TestCase("http://localhost:5180", "127.0.0.1", HttpStatusCode.OK)]
    [TestCase("http://localhost:5180", "::1", HttpStatusCode.OK)]
    [TestCase("http://localhost:5180", "::ffff:127.0.0.1", HttpStatusCode.OK)]
    [TestCase("http://127.0.0.1:5180", "127.0.0.1", HttpStatusCode.OK)]
    [TestCase("http://localhost:5180", "192.168.1.30", HttpStatusCode.Forbidden)]
    [TestCase("http://127.0.0.1:5180", "192.168.1.30", HttpStatusCode.Forbidden)]
    [TestCase("http://[::1]:5180", "fd00::30", HttpStatusCode.Forbidden)]
    [TestCase("http://localhost:5180", null, HttpStatusCode.Forbidden)]
    [TestCase("http://pc.lan:5180", "192.168.1.30", HttpStatusCode.OK)]
    [TestCase("http://pc.lan:5180", null, HttpStatusCode.OK)]
    [TestCase("http://pc.lan:4300", "192.168.1.30", HttpStatusCode.Forbidden)]
    public async Task G3_with_lan_access_a_loopback_origin_is_own_only_on_a_loopback_connection(
        string origin, string? address, HttpStatusCode expected)
    {
        await using var app = await StartAsync(hosting =>
        {
            hosting.AllowLanAccess = true;
            hosting.LanHosts = ["pc.lan"];
        });

        (await SendFromAsync(app, LanApiHost, origin, address)).ShouldBe(expected);
    }

    [Test]
    public async Task G3_the_host_switch_for_forwarded_headers_with_lan_access_stops_the_start()
    {
        var failure = await Should.ThrowAsync<InvalidOperationException>(() => StartAsync(
            hosting =>
            {
                hosting.AllowLanAccess = true;
                hosting.LanHosts = ["pc.lan"];
            },
            new() { ["ForwardedHeaders_Enabled"] = "true" }));

        failure.Message.ShouldContain(KcHostingConfigurationCheck.LanForwardedHeadersProblem);
    }

    [Test]
    public async Task G3_the_host_switch_for_forwarded_headers_without_lan_access_still_starts()
    {
        await using var app = await StartAsync(_ => { }, new() { ["ForwardedHeaders_Enabled"] = "true" });
    }

    [TestCase(null)]
    [TestCase("192.168.1.30")]
    public async Task G3_without_lan_access_the_connection_is_not_looked_at(string? address)
    {
        await using var app = await StartAsync(_ => { });

        (await SendFromAsync(app, "127.0.0.1:5180", "http://localhost:5180", address)).ShouldBe(HttpStatusCode.OK);
    }

    private static void OmittingCompanyServer(KcHostingOptions hosting)
    {
        CompanyServerBehindProxy(hosting);
        hosting.OmitLoopbackHosts = true;
    }

    [TestCase(ServerModeHost.PublicOrigin, HttpStatusCode.OK)]
    [TestCase("http://localhost", HttpStatusCode.Forbidden)]
    [TestCase("http://app.example.org", HttpStatusCode.Forbidden)]
    public async Task G2_G3_the_server_mode_ignores_the_local_switches(string origin, HttpStatusCode expected)
    {
        await using var host = await ServerModeHost.StartAsync(
            map: web => web.MapPost(WritePath, () => "ok"),
            hosting: hosting =>
            {
                hosting.OmitLoopbackHosts = true;
                hosting.AllowLanAccess = true;
            });
        var request = new HttpRequestMessage(HttpMethod.Post, WritePath);
        request.Headers.TryAddWithoutValidation("Origin", origin);
        request.Headers.TryAddWithoutValidation("Cookie", SessionCookie);

        (await ServerPipelineTests.PublicClient(host).SendAsync(request)).StatusCode.ShouldBe(expected);
    }

    private static void CompanyServerBehindProxy(KcHostingOptions hosting)
    {
        hosting.AllowLanAccess = true;
        hosting.LanHosts = [PublicName];
        hosting.AllowedCookieOrigins = [PublicHttpsOrigin];
        hosting.OriginRuleCookieNames = ["session"];
    }

    private static Task<WebApplication> StartAsync(
        Action<KcHostingOptions> hosting,
        Dictionary<string, string?>? configuration = null,
        Action<IServiceCollection>? services = null) =>
        HostingStartCheckTests.StartWebAsync(
            hosting,
            configuration,
            services: services,
            pipeline: app => app.MapMethods(WritePath, ["GET", "POST"], () => "ok"));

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

    private static async Task<HttpStatusCode> SendFromAsync(WebApplication app, string host, string origin, string? address)
    {
        var context = await app.GetTestServer().SendAsync(request =>
        {
            request.Connection.RemoteIpAddress = address is null ? null : IPAddress.Parse(address);
            request.Request.Method = HttpMethods.Post;
            request.Request.Scheme = Uri.UriSchemeHttp;
            request.Request.Host = new HostString(host);
            request.Request.Path = WritePath;
            request.Request.Headers.Origin = origin;
            request.Request.Headers["Sec-Fetch-Site"] = "same-origin";
            request.Request.Headers.Cookie = SessionCookie;
        });
        return (HttpStatusCode)context.Response.StatusCode;
    }
}
