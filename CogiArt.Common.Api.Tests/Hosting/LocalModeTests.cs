// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Hosting;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Hosting;

/// <summary>
/// The local mode: a host filter for this computer's names (127.0.0.1, localhost, [::1]; LAN names only with AllowLanAccess), the Origin
/// rule for writes with same-port loopback origins as the app's own (any of the three names), explicit extra origins (browser
/// extensions, also as a per-browser wildcard), Tauri origins only when opted in, both opt-outs, and the start refused for a binding beyond
/// this computer unless AllowLanAccess (configuration and a listener added in code). The browser-extension pattern (anonymous pairing,
/// bearer writes on parametrised routes, Origin of the extension) is proven in both modes. The tests Setup_a to Setup_f pin the option
/// set README section 10 gives per setup (Setup_f: G1 and G2 together): a typical request passes, a foreign origin and a foreign host are refused.
/// </summary>
[TestFixture]
public class LocalModeTests
{
    private const string WritePath = "/write";
    private const string ApiBase = "http://127.0.0.1:5180/";
    private const string ChromeExtension = "chrome-extension://abcdefghijklmnopabcdefghijklmnop";
    private const string FirefoxExtension = "moz-extension://0f8e8a2c-5b1d-4e3a-9c1f-2a7b6d4e8f10";

    [TestCase("127.0.0.1:5180", HttpStatusCode.OK)]
    [TestCase("localhost:5180", HttpStatusCode.OK)]
    [TestCase("[::1]:5180", HttpStatusCode.OK)]
    [TestCase("LOCALHOST:5180", HttpStatusCode.OK)]
    [TestCase("evil.example:5180", HttpStatusCode.BadRequest)]
    [TestCase("192.168.1.20:5180", HttpStatusCode.BadRequest)]
    [TestCase("pc.lan:5180", HttpStatusCode.BadRequest)]
    public async Task The_host_filter_accepts_this_computers_names_only(string host, HttpStatusCode expected)
    {
        await using var app = await StartAsync(hosting => hosting.LanHosts = ["pc.lan"]);

        (await SendAsync(app, HttpMethod.Get, host, origin: null)).StatusCode.ShouldBe(expected);
    }

    [TestCase("pc.lan:5180", HttpStatusCode.OK)]
    [TestCase("192.168.1.20:5180", HttpStatusCode.OK)]
    [TestCase("other.lan:5180", HttpStatusCode.BadRequest)]
    public async Task With_lan_access_the_host_filter_accepts_the_lan_hosts(string host, HttpStatusCode expected)
    {
        await using var app = await StartAsync(hosting =>
        {
            hosting.AllowLanAccess = true;
            hosting.LanHosts = ["pc.lan", "192.168.1.20"];
        });

        (await SendAsync(app, HttpMethod.Get, host, origin: null)).StatusCode.ShouldBe(expected);
    }

    [TestCase("127.0.0.1:5180", "http://127.0.0.1:5180", "same-origin", HttpStatusCode.OK)]
    [TestCase("127.0.0.1:5180", "http://localhost:5180", "cross-site", HttpStatusCode.OK)]
    [TestCase("127.0.0.1:5180", "http://[::1]:5180", "cross-site", HttpStatusCode.OK)]
    [TestCase("localhost:5180", "http://127.0.0.1:5180", null, HttpStatusCode.OK)]
    [TestCase("[::1]:5180", "http://LOCALHOST:5180", null, HttpStatusCode.OK)]
    [TestCase("127.0.0.1:5180", "http://localhost:4300", "same-site", HttpStatusCode.Forbidden)]
    [TestCase("127.0.0.1:5180", "https://127.0.0.1:5180", null, HttpStatusCode.Forbidden)]
    [TestCase("127.0.0.1:5180", "https://evil.example", "cross-site", HttpStatusCode.Forbidden)]
    [TestCase("127.0.0.1:5180", "null", null, HttpStatusCode.Forbidden)]
    [TestCase("127.0.0.1:5180", "http://pc.lan:5180", null, HttpStatusCode.Forbidden)]
    [TestCase("127.0.0.1:5180", "tauri://localhost", null, HttpStatusCode.Forbidden)]
    [TestCase("127.0.0.1:5180", "http://tauri.localhost", null, HttpStatusCode.Forbidden)]
    [TestCase("127.0.0.1:5180", ChromeExtension, "none", HttpStatusCode.Forbidden)]
    [TestCase("127.0.0.1:5180", null, "cross-site", HttpStatusCode.Forbidden)]
    [TestCase("127.0.0.1:5180", null, null, HttpStatusCode.OK)]
    public async Task Writes_need_a_same_port_loopback_origin(string host, string? origin, string? fetchSite, HttpStatusCode expected)
    {
        await using var app = await StartAsync(hosting => hosting.LanHosts = ["pc.lan"]);

        (await SendAsync(app, HttpMethod.Post, host, origin, fetchSite)).StatusCode.ShouldBe(expected);
    }

    [TestCase("POST", "127.0.0.1:5180", "http://127.0.0.1:5180", HttpStatusCode.OK)]
    [TestCase("POST", "127.0.0.1:5180", "https://evil.example", HttpStatusCode.Forbidden)]
    public async Task Answers_and_origin_refusals_carry_the_permissions_policy_but_no_other_server_header(
        string method, string host, string? origin, HttpStatusCode expected)
    {
        await using var app = await StartAsync();

        using var answer = await SendAsync(app, new HttpMethod(method), host, origin);

        answer.StatusCode.ShouldBe(expected);
        answer.Headers.GetValues(KcSecurityHeadersMiddleware.PermissionsPolicyHeaderName).Single().ShouldBe(KcHostingOptions.DefaultPermissionsPolicy);
        answer.Headers.Contains("X-Frame-Options").ShouldBeFalse();
        answer.Headers.Contains("Content-Security-Policy").ShouldBeFalse();
    }

    [Test]
    public async Task The_permissions_policy_follows_the_option_and_a_blank_one_sends_none()
    {
        await using (var microphone = await StartAsync(hosting => hosting.PermissionsPolicy = KcHostingOptions.PermissionsPolicyWithMicrophone))
        {
            using var answer = await SendAsync(microphone, HttpMethod.Get, "127.0.0.1:5180", origin: null);
            answer.Headers.GetValues(KcSecurityHeadersMiddleware.PermissionsPolicyHeaderName).Single()
                .ShouldBe(KcHostingOptions.PermissionsPolicyWithMicrophone);
        }

        await using var blank = await StartAsync(hosting => hosting.PermissionsPolicy = " ");
        using var none = await SendAsync(blank, HttpMethod.Get, "127.0.0.1:5180", origin: null);
        none.Headers.Contains(KcSecurityHeadersMiddleware.PermissionsPolicyHeaderName).ShouldBeFalse();
    }

    [Test]
    public async Task A_speech_app_without_an_option_allows_its_own_microphone_and_says_so_at_the_start()
    {
        var logs = new LogCapture();
        await using var app = await HostingStartCheckTests.StartWebAsync(
            _ => { }, logs: logs, pipeline: web => web.MapGet(WritePath, () => "ok"), speech: true);

        using var answer = await SendAsync(app, HttpMethod.Get, "127.0.0.1:5180", origin: null);

        answer.Headers.GetValues(KcSecurityHeadersMiddleware.PermissionsPolicyHeaderName).Single().ShouldBe(KcHostingOptions.PermissionsPolicyWithMicrophone);
        logs.Messages.ShouldContain(message =>
            message.Contains("Permissions-Policy", StringComparison.Ordinal)
            && message.Contains(KcHostingOptions.PermissionsPolicyWithMicrophone, StringComparison.Ordinal));
    }

    [Test]
    public async Task An_explicit_option_wins_over_the_speech_default()
    {
        await using var app = await HostingStartCheckTests.StartWebAsync(
            hosting => hosting.PermissionsPolicy = KcHostingOptions.DefaultPermissionsPolicy,
            pipeline: web => web.MapGet(WritePath, () => "ok"),
            speech: true);

        using var answer = await SendAsync(app, HttpMethod.Get, "127.0.0.1:5180", origin: null);

        answer.Headers.GetValues(KcSecurityHeadersMiddleware.PermissionsPolicyHeaderName).Single().ShouldBe(KcHostingOptions.DefaultPermissionsPolicy);
    }

    [Test]
    public async Task An_app_without_speech_logs_the_policy_that_denies_the_microphone()
    {
        var logs = new LogCapture();
        await using var app = await HostingStartCheckTests.StartWebAsync(_ => { }, logs: logs);

        logs.Messages.ShouldContain(message =>
            message.Contains("Permissions-Policy", StringComparison.Ordinal)
            && message.Contains(KcHostingOptions.DefaultPermissionsPolicy, StringComparison.Ordinal));
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task A_permissions_policy_the_app_sets_in_its_own_middleware_is_the_only_one(bool atStarting)
    {
        await using var app = await HostingStartCheckTests.StartWebAsync(
            _ => { },
            pipeline: web =>
            {
                web.Use((context, next) =>
                {
                    if (atStarting)
                    {
                        context.Response.OnStarting(() =>
                        {
                            context.Response.Headers.Append(KcSecurityHeadersMiddleware.PermissionsPolicyHeaderName, "camera=()");
                            return Task.CompletedTask;
                        });
                    }
                    else
                    {
                        context.Response.Headers.Append(KcSecurityHeadersMiddleware.PermissionsPolicyHeaderName, "camera=()");
                    }

                    return next(context);
                });
                web.MapGet(WritePath, () => "ok");
            });

        using var answer = await SendAsync(app, HttpMethod.Get, "127.0.0.1:5180", origin: null);

        answer.Headers.GetValues(KcSecurityHeadersMiddleware.PermissionsPolicyHeaderName).ShouldBe(["camera=()"]);
    }

    [Test]
    public async Task A_permissions_policy_the_app_set_itself_is_kept()
    {
        await using var app = await HostingStartCheckTests.StartWebAsync(
            _ => { },
            pipeline: web => web.MapGet(WritePath, (Microsoft.AspNetCore.Http.HttpContext context) =>
            {
                context.Response.Headers[KcSecurityHeadersMiddleware.PermissionsPolicyHeaderName] = "camera=()";
                return "ok";
            }));

        using var answer = await SendAsync(app, HttpMethod.Get, "127.0.0.1:5180", origin: null);

        answer.Headers.GetValues(KcSecurityHeadersMiddleware.PermissionsPolicyHeaderName).Single().ShouldBe("camera=()");
    }

    [TestCase(null, HttpStatusCode.Forbidden)]
    [TestCase("same-origin", HttpStatusCode.OK)]
    public async Task A_cookie_write_without_origin_needs_a_same_origin_fetch(string? fetchSite, HttpStatusCode expected)
    {
        await using var app = await StartAsync();

        (await SendAsync(app, HttpMethod.Post, "127.0.0.1:5180", origin: null, fetchSite, cookie: "session=1")).StatusCode.ShouldBe(expected);
    }

    [Test]
    public async Task With_lan_access_a_same_port_lan_origin_passes()
    {
        await using var app = await StartAsync(hosting =>
        {
            hosting.AllowLanAccess = true;
            hosting.LanHosts = ["pc.lan"];
        });

        (await SendAsync(app, HttpMethod.Post, "pc.lan:5180", "http://pc.lan:5180")).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await SendAsync(app, HttpMethod.Post, "pc.lan:5180", "http://pc.lan:4300")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [TestCase(false, false, HttpStatusCode.Forbidden)]
    [TestCase(true, false, HttpStatusCode.Forbidden)]
    [TestCase(true, true, HttpStatusCode.OK)]
    public async Task Behind_a_tls_proxy_the_cookie_signed_page_needs_lan_hosts_and_a_cookie_allowed_origin(
        bool allowed, bool cookieAllowed, HttpStatusCode expected)
    {
        await using var app = await StartAsync(hosting =>
        {
            hosting.AllowLanAccess = true;
            hosting.LanHosts = ["notes.example.org"];
            hosting.AllowedOrigins = allowed && !cookieAllowed ? ["https://notes.example.org"] : [];
            hosting.AllowedCookieOrigins = cookieAllowed ? ["https://notes.example.org"] : [];
        });
        var client = app.GetTestClient();
        client.BaseAddress = new Uri("http://notes.example.org/");
        var request = new HttpRequestMessage(HttpMethod.Post, WritePath);
        request.Headers.TryAddWithoutValidation("Origin", "https://notes.example.org");
        request.Headers.TryAddWithoutValidation("Sec-Fetch-Site", "same-origin");
        request.Headers.TryAddWithoutValidation("X-Forwarded-Proto", "https");
        request.Headers.TryAddWithoutValidation("Cookie", "session=1");

        (await client.SendAsync(request)).StatusCode.ShouldBe(expected);
    }

    [Test]
    public async Task Behind_a_proxy_a_public_name_without_lan_access_is_refused_by_the_host_filter()
    {
        await using var app = await StartAsync(hosting => hosting.LanHosts = ["notes.example.org"]);

        (await SendAsync(app, HttpMethod.Get, "notes.example.org", origin: null)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [TestCase("tauri://localhost")]
    [TestCase("http://tauri.localhost")]
    [TestCase("https://tauri.localhost")]
    public async Task Tauri_origins_pass_only_when_opted_in(string origin)
    {
        await using var app = await StartAsync(hosting => hosting.AllowTauriOrigins = true);

        (await SendAsync(app, HttpMethod.Post, "127.0.0.1:5180", origin, "cross-site")).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [TestCase(null)]
    [TestCase("none")]
    [TestCase("cross-site")]
    public async Task An_allowed_extension_origin_passes_whatever_the_fetch_site(string? fetchSite)
    {
        await using var app = await StartAsync(hosting => hosting.AllowedOrigins = [ChromeExtension.ToUpperInvariant()]);

        (await SendAsync(app, HttpMethod.Post, "127.0.0.1:5180", ChromeExtension, fetchSite)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await SendAsync(app, HttpMethod.Post, "127.0.0.1:5180", "chrome-extension://ponmlkjihgfedcbaponmlkjihgfedcba", fetchSite))
            .StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task The_opt_outs_switch_off_the_origin_rule_and_the_host_filter()
    {
        await using var app = await StartAsync(hosting =>
        {
            hosting.LocalOriginRuleEnabled = false;
            hosting.LocalHostFilteringEnabled = false;
        });

        (await SendAsync(app, HttpMethod.Post, "127.0.0.1:5180", "https://evil.example", "cross-site")).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await SendAsync(app, HttpMethod.Get, "evil.example:5180", origin: null)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [TestCase("Kestrel:Endpoints:Lan:Url", "http://0.0.0.0:5180")]
    [TestCase("Kestrel:Endpoints:Lan:Url", "http://192.168.1.20:5180")]
    [TestCase("urls", "http://*:5180")]
    [TestCase("http_ports", "8080")]
    [TestCase("https_ports", "8443")]
    public async Task A_binding_beyond_this_computer_stops_the_start_unless_lan_access_is_allowed(string key, string value)
    {
        var failure = await Should.ThrowAsync<InvalidOperationException>(() =>
            HostingStartCheckTests.StartWebAsync(_ => { }, configuration: new() { [key] = value }));

        failure.Message.ShouldStartWith(KcHostingConfigurationCheck.LocalStartRefusedPrefix);
        failure.Message.ShouldContain("Hosting:AllowLanAccess");
        failure.Message.ShouldContain("options.Hosting.AllowLanAccess");
        await using var allowed = await HostingStartCheckTests.StartWebAsync(
            hosting => hosting.AllowLanAccess = true, configuration: new() { [key] = value });
    }

    [Test]
    public async Task A_loopback_binding_starts()
    {
        await using var app = await HostingStartCheckTests.StartWebAsync(
            _ => { },
            configuration: new() { ["Kestrel:Endpoints:A:Url"] = "http://127.0.0.1:5180", ["urls"] = "http://localhost:5181;http://[::1]:5182" });
    }

    [Test]
    public async Task A_listener_added_in_code_beyond_this_computer_stops_the_host()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = Environments.Production });
        builder.Logging.ClearProviders();
        builder.WebHost.ConfigureKestrel(kestrel => kestrel.ListenAnyIP(0));
        builder.Services.AddDbContext<Integration.PreferencesOnlyTestDbContext>(
            options => options.UseNpgsql(HostingStartCheckTests.ClosedDatabase).UseSnakeCaseNamingConvention());
        builder.Services.AddCogiArtCommon<Integration.PreferencesOnlyTestDbContext>(options => options.Speech.Enabled = false);
        await using var app = builder.Build();

        var failure = await Should.ThrowAsync<InvalidOperationException>(() => app.StartAsync());

        failure.Message.ShouldStartWith(KcHostingConfigurationCheck.LocalStartRefusedPrefix);
        failure.Message.ShouldContain("options.Hosting.AllowLanAccess");
    }

    [TestCase("*")]
    [TestCase("null")]
    [TestCase("https://*.example.org")]
    [TestCase("http://localhost:4300/app")]
    [TestCase("localhost:4300")]
    public async Task A_wrong_allowed_origin_stops_the_start(string origin)
    {
        var failure = await Should.ThrowAsync<InvalidOperationException>(() =>
            HostingStartCheckTests.StartWebAsync(hosting => hosting.AllowedOrigins = [origin]));

        failure.Message.ShouldContain(KcHostingConfigurationCheck.AllowedOriginsProblem);
    }

    [TestCase("http://pc.lan")]
    [TestCase("pc.lan:5180")]
    [TestCase("*.lan")]
    public async Task A_wrong_lan_host_stops_the_start(string lanHost)
    {
        var failure = await Should.ThrowAsync<InvalidOperationException>(() =>
            HostingStartCheckTests.StartWebAsync(hosting => hosting.LanHosts = [lanHost]));

        failure.Message.ShouldContain(KcHostingConfigurationCheck.LanHostsProblem);
    }

    [TestCase(false, "POST", "/api/device/pair")]
    [TestCase(false, "PUT", "/api/device/entries/7")]
    [TestCase(false, "DELETE", "/api/device/entries/7")]
    [TestCase(true, "POST", "/api/device/pair")]
    [TestCase(true, "PUT", "/api/device/entries/7")]
    [TestCase(true, "DELETE", "/api/device/entries/7")]
    public async Task A_browser_extension_with_a_device_token_works_in_both_modes_only_when_allowed(bool server, string method, string path)
    {
        foreach (var (origin, fetchSite) in new[] { (ChromeExtension, "none"), (FirefoxExtension, "cross-site"), (ChromeExtension, (string?)null) })
        {
            (await ExtensionWriteAsync(server, allowed: false, method, path, origin, fetchSite)).ShouldBe(HttpStatusCode.Forbidden);
            (await ExtensionWriteAsync(server, allowed: true, method, path, origin, fetchSite)).ShouldBe(HttpStatusCode.OK);
        }
    }

    [Test]
    public async Task Setup_a_single_pc_on_loopback_works_with_the_defaults()
    {
        await using var app = await StartAsync(SetupA);

        (await SendAsync(app, HttpMethod.Post, "127.0.0.1:5180", "http://127.0.0.1:5180", "same-origin", "session=1"))
            .StatusCode.ShouldBe(HttpStatusCode.OK);
        (await SendAsync(app, HttpMethod.Post, "127.0.0.1:5180", "https://evil.example", "cross-site")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await SendAsync(app, HttpMethod.Get, "evil.example:5180", origin: null)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task Setup_b_a_reverse_proxy_that_forwards_the_public_host_needs_lan_access_lan_hosts_and_the_cookie_origin()
    {
        await using var app = await StartAsync(SetupBForwardedHost);

        (await SendAsync(app, HttpMethod.Post, "notes.example.org", "https://notes.example.org", "same-origin", "session=1"))
            .StatusCode.ShouldBe(HttpStatusCode.OK);
        (await SendAsync(app, HttpMethod.Post, "notes.example.org", "https://evil.example", "cross-site", "session=1"))
            .StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await SendAsync(app, HttpMethod.Get, "other.example.org", origin: null)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task Setup_b_a_reverse_proxy_that_sends_a_loopback_host_needs_only_the_cookie_origin()
    {
        await using var app = await StartAsync(SetupBLoopbackHost);

        (await SendAsync(app, HttpMethod.Post, "127.0.0.1:5180", "https://notes.example.org", "same-origin", "session=1"))
            .StatusCode.ShouldBe(HttpStatusCode.OK);
        (await SendAsync(app, HttpMethod.Post, "127.0.0.1:5180", "https://evil.example", "cross-site", "session=1"))
            .StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await SendAsync(app, HttpMethod.Get, "notes.example.org", origin: null)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task Setup_c_lan_access_accepts_the_lan_hosts_and_the_web_ui_origin_on_another_port()
    {
        await using var app = await StartAsync(SetupC);

        (await SendAsync(app, HttpMethod.Post, "pc.lan:5180", "http://pc.lan:5180", "same-origin", "session=1"))
            .StatusCode.ShouldBe(HttpStatusCode.OK);
        (await SendAsync(app, HttpMethod.Post, "192.168.1.20:5180", "http://pc.lan:4300", "same-site", "session=1"))
            .StatusCode.ShouldBe(HttpStatusCode.OK);
        (await SendAsync(app, HttpMethod.Post, "pc.lan:5180", "http://evil.lan:5180", "cross-site", "session=1"))
            .StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await SendAsync(app, HttpMethod.Get, "other.lan:5180", origin: null)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task Setup_d_a_browser_extension_writes_with_its_bearer_token_but_never_with_the_app_cookie()
    {
        await using var app = await StartAsync(SetupD);

        (await SendAsync(app, HttpMethod.Post, "127.0.0.1:5180", ChromeExtension, "none")).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await SendAsync(app, HttpMethod.Post, "localhost:5180", FirefoxExtension, "cross-site")).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await SendAsync(app, HttpMethod.Post, "127.0.0.1:5180", ChromeExtension, "none", "session=1")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await SendAsync(app, HttpMethod.Post, "127.0.0.1:5180", "https://evil.example", "cross-site")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task Setup_e_a_tauri_shell_writes_with_the_app_cookie()
    {
        await using var app = await StartAsync(SetupE);

        (await SendAsync(app, HttpMethod.Post, "127.0.0.1:5180", "tauri://localhost", "cross-site", "session=1")).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await SendAsync(app, HttpMethod.Post, "127.0.0.1:5180", "http://tauri.localhost", "cross-site", "session=1"))
            .StatusCode.ShouldBe(HttpStatusCode.OK);
        (await SendAsync(app, HttpMethod.Post, "127.0.0.1:5180", "https://evil.example", "cross-site", "session=1"))
            .StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Test]
    public async Task Setup_f_a_company_server_behind_a_tls_proxy_counts_only_the_public_origin_and_host()
    {
        await using var app = await StartAsync(SetupF);

        (await SendAsync(app, HttpMethod.Post, "notes.example.org", "https://notes.example.org", "same-origin", "session=1"))
            .StatusCode.ShouldBe(HttpStatusCode.OK);
        (await SendAsync(app, HttpMethod.Post, "notes.example.org", "http://notes.example.org", "same-origin", "session=1"))
            .StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await SendAsync(app, HttpMethod.Post, "notes.example.org", "http://localhost", "same-origin", "session=1"))
            .StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await SendAsync(app, HttpMethod.Post, "notes.example.org", "https://evil.example", "cross-site", "session=1"))
            .StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await SendAsync(app, HttpMethod.Get, "localhost:5180", origin: null)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await SendAsync(app, HttpMethod.Get, "other.example.org", origin: null)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    private static void SetupA(KcHostingOptions hosting)
    {
    }

    private static void SetupBForwardedHost(KcHostingOptions hosting)
    {
        hosting.AllowLanAccess = true;
        hosting.LanHosts = ["notes.example.org"];
        hosting.AllowedCookieOrigins = ["https://notes.example.org"];
    }

    private static void SetupBLoopbackHost(KcHostingOptions hosting) => hosting.AllowedCookieOrigins = ["https://notes.example.org"];

    private static void SetupC(KcHostingOptions hosting)
    {
        hosting.AllowLanAccess = true;
        hosting.LanHosts = ["pc.lan", "192.168.1.20"];
        hosting.AllowedCookieOrigins = ["http://pc.lan:4300"];
    }

    private static void SetupD(KcHostingOptions hosting)
    {
        hosting.AllowedOrigins = [KcAllowedOrigins.ChromeExtensionWildcard, KcAllowedOrigins.FirefoxExtensionWildcard];
        hosting.OriginRuleCookieNames = ["session"];
    }

    private static void SetupE(KcHostingOptions hosting) => hosting.AllowTauriOrigins = true;

    private static void SetupF(KcHostingOptions hosting)
    {
        hosting.AllowLanAccess = true;
        hosting.LanHosts = ["notes.example.org"];
        hosting.AllowedCookieOrigins = ["https://notes.example.org"];
        hosting.ExplicitOwnOriginsOnly = true;
        hosting.OmitLoopbackHosts = true;
    }

    private static async Task<HttpStatusCode> ExtensionWriteAsync(
        bool server, bool allowed, string method, string path, string origin, string? fetchSite)
    {
        void Configure(KcHostingOptions hosting)
        {
            hosting.OriginRuleCookieNames = ["session"];
            if (allowed)
            {
                hosting.AllowedOrigins = ["chrome-extension://*", "moz-extension://*"];
            }
        }

        var request = new HttpRequestMessage(new HttpMethod(method), path);
        request.Headers.TryAddWithoutValidation("Origin", origin);
        if (fetchSite is not null)
        {
            request.Headers.TryAddWithoutValidation("Sec-Fetch-Site", fetchSite);
        }

        if (!path.EndsWith("/pair", StringComparison.Ordinal))
        {
            request.Headers.TryAddWithoutValidation("Authorization", "Bearer device-token");
        }

        if (server)
        {
            await using var host = await ServerModeHost.StartAsync(map: MapDevice, hosting: Configure);
            return (await ServerPipelineTests.PublicClient(host).SendAsync(request)).StatusCode;
        }

        await using var app = await StartAsync(Configure);
        var client = app.GetTestClient();
        client.BaseAddress = new Uri(ApiBase);
        return (await client.SendAsync(request)).StatusCode;
    }

    private static void MapDevice(WebApplication app)
    {
        app.MapPost("/api/device/pair", () => "paired");
        app.MapMethods("/api/device/entries/{id}", ["PUT", "DELETE"], (string id) => id);
    }

    private static Task<WebApplication> StartAsync(Action<KcHostingOptions>? hosting = null) =>
        HostingStartCheckTests.StartWebAsync(
            options => hosting?.Invoke(options),
            pipeline: app =>
            {
                app.MapMethods(WritePath, ["GET", "POST"], () => "ok");
                MapDevice(app);
            });

    private static Task<HttpResponseMessage> SendAsync(
        WebApplication app, HttpMethod method, string host, string? origin, string? fetchSite = null, string? cookie = null)
    {
        var client = app.GetTestClient();
        client.BaseAddress = new Uri($"http://{host}/");
        var request = new HttpRequestMessage(method, WritePath);
        if (origin is not null)
        {
            request.Headers.TryAddWithoutValidation("Origin", origin);
        }

        if (fetchSite is not null)
        {
            request.Headers.TryAddWithoutValidation("Sec-Fetch-Site", fetchSite);
        }

        if (cookie is not null)
        {
            request.Headers.TryAddWithoutValidation("Cookie", cookie);
        }

        return client.SendAsync(request);
    }
}
