// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using CogiArt.Common.Api.Hosting;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Net.Http.Headers;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Hosting;

/// <summary>
/// The steps the server mode puts in front of the app's pipeline (ported cases of the reference app): forwarded headers only from the
/// trusted proxy and one hop deep (socket: only a connection without an address; network: only from it, also IPv4-mapped; loopback and
/// strangers never), leftovers flagged with one warning and a degraded health check, HSTS on forwarded https only (one year, subdomains,
/// preload only when asked), exactly the public host, and the security headers. The local mode adds none of it. The test server has no
/// client address; a test startup filter in front sets one from <see cref="CallerHeader"/>.
/// </summary>
[TestFixture]
public class ServerPipelineTests
{
    internal const string CallerHeader = "X-Test-Caller";
    private const string EchoPath = "/echo";
    private const string ForwardedFor = "X-Forwarded-For";
    private const string ForwardedProto = "X-Forwarded-Proto";
    private const string ClientAddress = "203.0.113.9";
    private const string SpoofedAddress = "192.0.2.44";
    private const string ProxyNetwork = "172.30.0.0/24";
    private const string HstsOneYear = "max-age=31536000; includeSubDomains";

    [TestCase(null, ClientAddress, "https", "")]
    [TestCase("127.0.0.1", "127.0.0.1", "http", ClientAddress)]
    [TestCase("::1", "::1", "http", ClientAddress)]
    [TestCase("172.30.0.5", "172.30.0.5", "http", ClientAddress)]
    public async Task Behind_the_socket_only_a_connection_without_an_address_sets_the_forwarded_headers(
        string? caller, string expectedAddress, string expectedScheme, string expectedLeftover)
    {
        await using var host = await StartAsync();

        var echo = await EchoAsync(host, caller, ClientAddress, "https");

        echo.ShouldBe($"{expectedAddress}|{expectedScheme}|{expectedLeftover}");
    }

    [TestCase("172.30.0.5", ClientAddress, "https")]
    [TestCase("::ffff:172.30.0.5", ClientAddress, "https")]
    [TestCase("198.51.100.7", "198.51.100.7", "http")]
    [TestCase("127.0.0.1", "127.0.0.1", "http")]
    public async Task With_a_proxy_network_only_a_caller_in_it_sets_the_forwarded_headers(string caller, string expectedAddress, string expectedScheme)
    {
        await using var host = await StartAsync(network: true);

        var echo = await EchoAsync(host, caller, ClientAddress, "https");

        echo.Split('|')[0].ShouldBe(expectedAddress);
        echo.Split('|')[1].ShouldBe(expectedScheme);
    }

    [Test]
    public async Task With_a_proxy_network_a_connection_without_an_address_is_not_the_proxy()
    {
        await using var host = await StartAsync(network: true);

        (await EchoAsync(host, null, ClientAddress, "https")).ShouldBe($"none|http|{ClientAddress}");
    }

    [Test]
    public async Task Fact_the_host_switch_applies_forwarded_headers_from_any_caller()
    {
        await using var app = await HostingStartCheckTests.StartWebAsync(
            _ => { },
            configuration: new() { ["ForwardedHeaders_Enabled"] = "true" },
            pipeline: web => MapEcho(web));

        var context = await app.GetTestServer().SendAsync(request =>
        {
            request.Connection.RemoteIpAddress = IPAddress.Parse("198.51.100.7");
            request.Request.Method = HttpMethods.Get;
            request.Request.Path = EchoPath;
            request.Request.Headers[ForwardedFor] = ClientAddress;
        });

        context.Connection.RemoteIpAddress.ShouldBe(IPAddress.Parse(ClientAddress));
    }
    [Test]
    public async Task The_host_switch_that_trusts_every_proxy_stops_the_server_mode()
    {
        var failure = await Should.ThrowAsync<InvalidOperationException>(() => ServerModeHost.StartAsync(
            map: app => MapEcho(app),
            hosting: options => options.TrustedProxyNetwork = ProxyNetwork,
            configuration: new() { ["urls"] = "http://127.0.0.1:5000", ["ForwardedHeaders_Enabled"] = "true" }));

        failure.Message.ShouldContain(KcHostingConfigurationCheck.ForwardedHeadersEnabledProblem);
    }
    [Test]
    public async Task Only_one_hop_is_taken_and_the_rest_is_a_flagged_leftover_with_one_warning()
    {
        var logs = new LogCapture();
        await using var host = await StartAsync(logs: logs);
        var state = host.App.Services.GetRequiredService<KcForwardedHeadersState>();

        (await EchoAsync(host, null, ClientAddress, null)).ShouldBe($"{ClientAddress}|http|");
        state.UnprocessedForwardedHeadersSeen.ShouldBeFalse();
        (await HealthAsync(host)).ShouldBe(HealthStatus.Healthy);

        (await EchoAsync(host, null, $"{SpoofedAddress}, {ClientAddress}", null)).ShouldBe($"{ClientAddress}|http|{SpoofedAddress}");
        await EchoAsync(host, "127.0.0.1", ClientAddress, null);

        state.UnprocessedForwardedHeadersSeen.ShouldBeTrue();
        logs.Messages.Count(message => message == KcForwardedHeadersState.LeftoverWarning).ShouldBe(1);
        logs.AllText.ShouldNotContain(text => text.Contains(SpoofedAddress));
        (await HealthAsync(host)).ShouldBe(HealthStatus.Degraded);
    }

    [Test]
    public async Task Hsts_is_sent_for_a_year_on_forwarded_https_only_and_preload_only_when_asked()
    {
        await using var host = await StartAsync();
        await using var preload = await StartAsync(hosting: hosting => hosting.HstsPreload = true);

        (await SendAsync(host, null, null, "https")).Headers.GetValues(HeaderNames.StrictTransportSecurity).Single().ShouldBe(HstsOneYear);
        (await SendAsync(host, null, null, null)).Headers.Contains(HeaderNames.StrictTransportSecurity).ShouldBeFalse();
        (await SendAsync(host, "127.0.0.1", null, "https")).Headers.Contains(HeaderNames.StrictTransportSecurity).ShouldBeFalse();
        (await SendAsync(preload, null, null, "https")).Headers.GetValues(HeaderNames.StrictTransportSecurity).Single()
            .ShouldBe(HstsOneYear + "; preload");
    }

    [Test]
    public async Task Only_the_public_host_is_answered()
    {
        await using var host = await StartAsync();
        var client = host.Client();
        client.BaseAddress = new Uri("http://localhost/");

        (await client.GetAsync(EchoPath)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await SendAsync(host, null, null, null)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task Every_answer_carries_the_security_headers_and_the_app_may_set_its_own()
    {
        await using var host = await StartAsync(hosting: hosting => hosting.PermissionsPolicy = " ");
        var client = PublicClient(host);

        foreach (var answer in new[] { await client.GetAsync(EchoPath), await client.GetAsync("/missing"), await client.GetAsync("/own-csp") })
        {
            answer.Headers.GetValues(HeaderNames.XContentTypeOptions).Single().ShouldBe("nosniff");
            answer.Headers.GetValues(HeaderNames.XFrameOptions).Single().ShouldBe("DENY");
            answer.Headers.GetValues("Referrer-Policy").Single().ShouldBe("no-referrer");
            answer.Headers.Contains("Permissions-Policy").ShouldBeFalse();
        }

        (await client.GetAsync(EchoPath)).Headers.GetValues(HeaderNames.ContentSecurityPolicy).Single()
            .ShouldBe(KcHostingOptions.DefaultContentSecurityPolicy);
        (await client.GetAsync("/own-csp")).Headers.GetValues(HeaderNames.ContentSecurityPolicy).Single().ShouldBe("default-src 'none'");
    }

    [Test]
    public async Task The_default_permissions_policy_denies_the_microphone_and_an_app_opts_in()
    {
        await using (var host = await StartAsync())
        {
            (await PublicClient(host).GetAsync(EchoPath)).Headers.GetValues("Permissions-Policy").Single()
                .ShouldBe("microphone=(), camera=(), geolocation=()");
        }

        await using (var host = await StartAsync(hosting: hosting => hosting.PermissionsPolicy = KcHostingOptions.PermissionsPolicyWithMicrophone))
        {
            (await PublicClient(host).GetAsync(EchoPath)).Headers.GetValues("Permissions-Policy").Single()
                .ShouldBe("microphone=(self), camera=(), geolocation=()");
        }
    }

    [Test]
    public async Task A_speech_app_without_an_option_allows_its_own_microphone()
    {
        await using var host = await ServerModeHost.StartAsync(map: MapEcho, speech: true);

        (await PublicClient(host).GetAsync(EchoPath)).Headers.GetValues("Permissions-Policy").Single()
            .ShouldBe(KcHostingOptions.PermissionsPolicyWithMicrophone);
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task A_permissions_policy_the_app_sets_in_its_own_middleware_is_the_only_one(bool atStarting)
    {
        await using var host = await StartAsync(map: app => app.Use((context, next) =>
        {
            if (atStarting)
            {
                context.Response.OnStarting(() =>
                {
                    context.Response.Headers.Append("Permissions-Policy", "camera=()");
                    return Task.CompletedTask;
                });
            }
            else
            {
                context.Response.Headers.Append("Permissions-Policy", "camera=()");
            }

            return next(context);
        }));

        var answer = await PublicClient(host).GetAsync(EchoPath);

        answer.Headers.GetValues("Permissions-Policy").ShouldBe(["camera=()"]);
    }

    [Test]
    public async Task The_local_mode_adds_no_step()
    {
        await using var app = await HostingStartCheckTests.StartWebAsync(
            _ => { },
            pipeline: web => MapEcho(web));
        var client = app.GetTestClient();
        var request = new HttpRequestMessage(HttpMethod.Get, EchoPath);
        request.Headers.Add(ForwardedFor, ClientAddress);
        request.Headers.Add(ForwardedProto, "https");

        var answer = await client.SendAsync(request);

        (await answer.Content.ReadAsStringAsync()).ShouldBe($"none|http|{ClientAddress}");
        answer.Headers.Contains(HeaderNames.XFrameOptions).ShouldBeFalse();
        answer.Headers.Contains(HeaderNames.StrictTransportSecurity).ShouldBeFalse();
    }

    internal static Task<ServerModeHost> StartAsync(
        bool network = false, LogCapture? logs = null, Action<KcHostingOptions>? hosting = null, Action<WebApplication>? map = null) =>
        ServerModeHost.StartAsync(
            map: app =>
            {
                MapEcho(app);
                app.MapGet("/own-csp", (HttpContext context) =>
                {
                    context.Response.Headers.ContentSecurityPolicy = "default-src 'none'";
                    return "own";
                });
                map?.Invoke(app);
            },
            hosting: options =>
            {
                if (network)
                {
                    options.TrustedProxyNetwork = ProxyNetwork;
                }

                hosting?.Invoke(options);
            },
            configuration: network ? new() { ["urls"] = "http://127.0.0.1:5000" } : null,
            logs: logs,
            services: services =>
            {
                services.AddTransient<IStartupFilter, TestCallerStartupFilter>();
                services.AddHealthChecks().AddCheck<KcForwardedHeadersHealthCheck>("forwarded");
            });

    internal static HttpClient PublicClient(ServerModeHost host)
    {
        var client = host.Client();
        client.BaseAddress = new Uri($"http://{ServerModeHost.PublicHost}/");
        return client;
    }

    private static void MapEcho(WebApplication app) =>
        app.MapGet(EchoPath, (HttpContext context) =>
            $"{context.Connection.RemoteIpAddress?.ToString() ?? "none"}|{context.Request.Scheme}|{context.Request.Headers[ForwardedFor]}");

    private static async Task<string> EchoAsync(ServerModeHost host, string? caller, string? forwardedFor, string? forwardedProto) =>
        await (await SendAsync(host, caller, forwardedFor, forwardedProto)).Content.ReadAsStringAsync();

    private static Task<HttpResponseMessage> SendAsync(ServerModeHost host, string? caller, string? forwardedFor, string? forwardedProto)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, EchoPath);
        if (caller is not null)
        {
            request.Headers.Add(CallerHeader, caller);
        }

        if (forwardedFor is not null)
        {
            request.Headers.Add(ForwardedFor, forwardedFor);
        }

        if (forwardedProto is not null)
        {
            request.Headers.Add(ForwardedProto, forwardedProto);
        }

        return PublicClient(host).SendAsync(request);
    }

    private static async Task<HealthStatus> HealthAsync(ServerModeHost host) =>
        (await host.App.Services.GetRequiredService<HealthCheckService>().CheckHealthAsync()).Status;
}
