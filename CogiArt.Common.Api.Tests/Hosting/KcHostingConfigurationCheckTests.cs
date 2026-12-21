// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Hosting;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Hosting;

/// <summary>
/// The configuration part of the server-mode start check (ported from the reference app's internet mode): every single condition fails
/// on its own, everything in order starts, and the local mode is never refused. A proxy on the same server is trusted by its Unix socket
/// only (every listener a socket, no proxy network); loopback is refused, sockets next to TCP listeners too, named pipes always. A headless
/// host (no web server) is checked only for the mode and the environment here. Also the public origin rule and the local warnings.
/// </summary>
[TestFixture]
public class KcHostingConfigurationCheckTests
{
    private const string PublicOrigin = "https://app.example.org";
    private const string PublicHost = "app.example.org";
    private const string ProxyNetwork = "172.30.0.0/24";
    private const string SocketUrl = "http://unix:/run/app/api.sock";

    private static readonly KcListeners Tcp = new("http://0.0.0.0:8080", null, null, []);

    [Test]
    public void A_complete_server_configuration_has_no_problem()
    {
        Problems(Server(), null).ShouldBeEmpty();
        Problems(Server(), "localhost;127.0.0.1").ShouldBeEmpty();
        Problems(Server(), PublicHost).ShouldBeEmpty();
        Problems(Server(), "APP.Example.org").ShouldBeEmpty();
    }

    [Test]
    public void The_local_mode_ignores_the_server_settings_and_refuses_only_a_binding_beyond_this_computer()
    {
        var local = new KcHostingOptions { PublicOrigin = "http://anything", TrustedProxyNetwork = "x", UnixSocketPath = "relative" };
        var loopback = new KcListeners("http://127.0.0.1:5180;http://[::1]:5181", null, null, ["http://localhost:5182", SocketUrl]);

        KcHostingConfigurationCheck.FindProblems(local, loopback, "*", isDevelopment: true, hasWebServer: true).ShouldBeEmpty();
        KcHostingConfigurationCheck.FindProblems(new KcHostingOptions(), KcListeners.Unknown, null, false, true).ShouldBeEmpty();
        KcHostingConfigurationCheck.FindProblems(local, Tcp, null, false, hasWebServer: true)
            .ShouldBe([KcHostingConfigurationCheck.LanAccessRequiredProblem]);
        KcHostingConfigurationCheck.FindProblems(local, Tcp, null, false, hasWebServer: false).ShouldBeEmpty();
        local.AllowLanAccess = true;
        KcHostingConfigurationCheck.FindProblems(local, Tcp, null, false, hasWebServer: true).ShouldBeEmpty();
    }

    [Test]
    public void An_undefined_mode_number_stops_the_start()
    {
        var options = new KcHostingOptions { Mode = (KcHostingMode)7 };

        KcHostingConfigurationCheck.FindProblems(options, Tcp, null, false, true).ShouldBe([KcHostingConfigurationCheck.UnknownModeProblem]);
    }

    [Test]
    public void The_development_environment_stops_the_server_mode_also_on_a_headless_host()
    {
        KcHostingConfigurationCheck.FindProblems(Server(), Tcp, null, isDevelopment: true, hasWebServer: true)
            .ShouldBe([KcHostingConfigurationCheck.DevelopmentProblem]);
        KcHostingConfigurationCheck.FindProblems(new KcHostingOptions { Mode = KcHostingMode.Server }, KcListeners.Unknown, null, true, false)
            .ShouldBe([KcHostingConfigurationCheck.DevelopmentProblem]);
    }

    [Test]
    public void A_headless_host_needs_no_origin_listener_or_proxy()
    {
        KcHostingConfigurationCheck.FindProblems(new KcHostingOptions { Mode = KcHostingMode.Server }, KcListeners.Unknown, "*", false, false)
            .ShouldBeEmpty();
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    [TestCase("http://app.example.org")]
    [TestCase("https://app.example.org/app")]
    [TestCase("https://app.example.org/?x=1")]
    [TestCase("https://app.example.org/#top")]
    [TestCase("https://user:pw@app.example.org")]
    [TestCase("https://5.222.34.170")]
    [TestCase("https://[2a01:4f9::1]")]
    [TestCase("app.example.org")]
    [TestCase("ftp://app.example.org")]
    [TestCase("https://localhost")]
    [TestCase("https://app")]
    [TestCase("https://app.localhost")]
    [TestCase("https://app.example.org.")]
    public void A_missing_or_wrong_public_origin_stops_the_start(string? origin)
    {
        var options = Server();
        options.PublicOrigin = origin;

        Problems(options, null).ShouldContain(KcHostingConfigurationCheck.PublicOriginProblem);
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("172.30.0.1")]
    [TestCase("not-a-network")]
    [TestCase("172.30.0.0/33")]
    public void A_missing_or_unreadable_proxy_network_stops_the_start(string? network)
    {
        var options = Server();
        options.TrustedProxyNetwork = network;

        Problems(options, null).ShouldBe([KcHostingConfigurationCheck.TrustedProxyNetworkMissingProblem]);
    }

    [TestCase("0.0.0.0/0")]
    [TestCase("10.0.0.0/8")]
    [TestCase("172.16.0.0/12")]
    [TestCase("::/0")]
    [TestCase("fd00::/8")]
    public void A_proxy_network_wider_than_a_docker_network_stops_the_start(string network)
    {
        var options = Server();
        options.TrustedProxyNetwork = network;

        Problems(options, null).ShouldBe([KcHostingConfigurationCheck.TrustedProxyNetworkTooWideProblem]);
    }

    [TestCase("172.17.0.0/16")]
    [TestCase("172.30.0.0/24")]
    [TestCase("10.20.0.0/24")]
    [TestCase("192.168.50.0/24")]
    [TestCase("fd12:3456:789a::/64")]
    public void A_private_docker_sized_proxy_network_is_accepted(string network)
    {
        var options = Server();
        options.TrustedProxyNetwork = network;

        Problems(options, null).ShouldBeEmpty();
    }

    [TestCase("127.0.0.0/16")]
    [TestCase("127.0.0.2/32")]
    [TestCase("8.8.8.0/24")]
    [TestCase("172.32.0.0/16")]
    [TestCase("192.169.0.0/24")]
    [TestCase("2001:db8::/64")]
    [TestCase("::/127")]
    public void A_proxy_network_outside_the_private_ranges_stops_the_start(string network)
    {
        var options = Server();
        options.TrustedProxyNetwork = network;

        Problems(options, null).ShouldBe([KcHostingConfigurationCheck.TrustedProxyNetworkNotPrivateProblem]);
    }

    [TestCase("127.0.0.1/32", "http://127.0.0.1:5080")]
    [TestCase("::1/128", "http://[::1]:5080")]
    [TestCase("127.0.0.1/32", "http://localhost:5080;http://127.0.0.1:5081")]
    [TestCase("127.0.0.1/32", null)]
    [TestCase("::1/128", "http://0.0.0.0:5080")]
    public void A_loopback_proxy_stops_the_start_even_when_the_api_listens_on_this_computer_alone(string network, string? urls)
    {
        var options = Server();
        options.TrustedProxyNetwork = network;

        Problems(options, null, new KcListeners(urls, null, null, [])).ShouldBe([KcHostingConfigurationCheck.LoopbackProxyProblem]);
    }

    [TestCase("http://unix:/run/app/api.sock", null)]
    [TestCase("http://unix:/run/app/api.sock", "")]
    [TestCase("http://unix:/run/app/api.sock;https://unix:/run/app/other.sock", "  ")]
    public void A_proxy_on_a_unix_socket_is_accepted_when_every_listener_is_a_socket_and_no_network_is_set(string urls, string? network)
    {
        var options = Server();
        options.TrustedProxyNetwork = network;
        var listeners = new KcListeners(urls, null, null, []);

        Problems(options, null, listeners).ShouldBeEmpty();
        KcHostingConfigurationCheck.TrustsUnixSocketProxy(network, listeners).ShouldBeTrue();
    }

    [Test]
    public void The_library_socket_alone_is_a_socket_only_listener()
    {
        var options = Server();
        options.TrustedProxyNetwork = null;
        options.UnixSocketPath = "/run/app/api.sock";
        var listeners = new KcListeners(null, null, null, [], options.UnixSocketPath);

        Problems(options, null, listeners).ShouldBeEmpty();
        KcHostingConfigurationCheck.TrustsUnixSocketProxy(null, listeners).ShouldBeTrue();
        listeners.UnixSocketPaths.ShouldBe(["/run/app/api.sock"]);
    }

    [TestCase("run/app/api.sock")]
    [TestCase("api.sock")]
    public void A_relative_socket_path_stops_the_start(string path)
    {
        var options = Server();
        options.TrustedProxyNetwork = null;
        options.UnixSocketPath = path;

        Problems(options, null, new KcListeners(null, null, null, [], path)).ShouldContain(KcHostingConfigurationCheck.UnixSocketPathProblem);
    }

    [TestCase("172.30.0.0/24")]
    [TestCase("127.0.0.1/32")]
    public void A_proxy_network_next_to_a_unix_socket_stops_the_start(string network)
    {
        var options = Server();
        options.TrustedProxyNetwork = network;
        var listeners = new KcListeners(SocketUrl, null, null, []);

        Problems(options, null, listeners).ShouldBe([KcHostingConfigurationCheck.UnixSocketWithProxyNetworkProblem]);
        KcHostingConfigurationCheck.TrustsUnixSocketProxy(network, listeners).ShouldBeFalse();
    }

    [TestCase("http://unix:/run/app/api.sock;http://127.0.0.1:5080", null, null, null, null)]
    [TestCase("http://unix:/run/app/api.sock", "8080", null, null, null)]
    [TestCase("http://unix:/run/app/api.sock", null, "8443", null, null)]
    [TestCase("http://unix:/run/app/api.sock", null, null, "http://127.0.0.1:5081", null)]
    [TestCase("http://127.0.0.1:5080", null, null, "http://unix:/run/app/api.sock", null)]
    [TestCase(null, null, null, "http://127.0.0.1:5081", "/run/app/api.sock")]
    [TestCase("http://127.0.0.1:5080", null, null, null, "/run/app/api.sock")]
    [TestCase(null, "8080", null, null, "/run/app/api.sock")]
    public void A_unix_socket_next_to_a_tcp_listener_stops_the_start(
        string? urls, string? httpPorts, string? httpsPorts, string? endpoint, string? librarySocket)
    {
        var options = Server();
        options.TrustedProxyNetwork = null;
        options.UnixSocketPath = librarySocket;
        var listeners = new KcListeners(urls, httpPorts, httpsPorts, endpoint is null ? [] : [endpoint], librarySocket);

        Problems(options, null, listeners).ShouldBe([KcHostingConfigurationCheck.MixedListenersProblem]);
        KcHostingConfigurationCheck.TrustsUnixSocketProxy(null, listeners).ShouldBeFalse();
    }

    [TestCase("http://pipe:/app-api")]
    [TestCase("http://unix:/run/app/api.sock;http://pipe:/app-api")]
    public void A_named_pipe_stops_the_start(string urls)
    {
        var options = Server();
        options.TrustedProxyNetwork = null;

        Problems(options, null, new KcListeners(urls, null, null, [])).ShouldContain(KcHostingConfigurationCheck.NamedPipeProblem);
        KcHostingConfigurationCheck.TrustsUnixSocketProxy(null, new KcListeners(urls, null, null, [])).ShouldBeFalse();
    }

    [TestCase("http://127.0.0.1:5080")]
    [TestCase(null)]
    public void Tcp_listeners_without_a_proxy_network_stop_the_start(string? urls)
    {
        var options = Server();
        options.TrustedProxyNetwork = null;

        Problems(options, null, new KcListeners(urls, null, null, [])).ShouldBe([KcHostingConfigurationCheck.TrustedProxyNetworkMissingProblem]);
    }

    [TestCase("http://unix:/run/app/api.sock", "/run/app/api.sock")]
    [TestCase("https://unix:/run/app/api.sock:/base", "/run/app/api.sock")]
    [TestCase("http://unix:/", null)]
    [TestCase("http://unix:run/app/api.sock", null)]
    [TestCase("http://UNIX:/run/app/api.sock", null)]
    [TestCase("http://127.0.0.1:5080", null)]
    [TestCase("unix:/run/app/api.sock", null)]
    public void A_unix_socket_url_is_read_the_way_kestrel_reads_it(string url, string? expected)
    {
        KcListeners.UnixSocketPathOf(url).ShouldBe(expected);
    }

    [TestCase("*")]
    [TestCase("evil.example")]
    [TestCase("app.example.org;evil.example")]
    [TestCase("localhost;evil.example")]
    public void An_allowed_hosts_value_that_differs_from_the_public_host_stops_the_start(string allowedHosts)
    {
        Problems(Server(), allowedHosts).ShouldBe([KcHostingConfigurationCheck.AllowedHostsProblem]);
    }

    [Test]
    public void Every_problem_is_named_at_once()
    {
        var options = new KcHostingOptions { Mode = KcHostingMode.Server };

        Problems(options, "*").ShouldBe(
        [
            KcHostingConfigurationCheck.PublicOriginProblem,
            KcHostingConfigurationCheck.TrustedProxyNetworkMissingProblem,
            KcHostingConfigurationCheck.AllowedHostsProblem,
        ]);
    }

    [TestCase("https://app.example.org", "https://app.example.org")]
    [TestCase("https://App.Example.ORG/", "https://app.example.org")]
    [TestCase(" https://app.example.org ", "https://app.example.org")]
    [TestCase("https://app.example.org:443", "https://app.example.org")]
    [TestCase("https://app.example.org:8443", "https://app.example.org:8443")]
    public void The_public_origin_is_normalised_as_a_browser_writes_it(string configured, string expected)
    {
        KcPublicOriginRule.Normalize(configured).ShouldBe(expected);
        KcPublicOriginRule.HostOf(configured).ShouldBe(PublicHost);
    }

    [Test]
    public void The_local_mode_warns_about_a_wildcard_host_only_with_its_own_host_filter_off()
    {
        var local = new KcHostingOptions();

        KcHostingWarnings.Find(local, "localhost;*").ShouldBeEmpty();
        local.LocalHostFilteringEnabled = false;
        KcHostingWarnings.Find(local, "localhost").ShouldBeEmpty();
        KcHostingWarnings.Find(local, "localhost;*").ShouldBe([KcHostingWarnings.AllowedHostsWildcardWarning]);
        KcHostingWarnings.Find(Server(), "*").ShouldBeEmpty();
    }

    [Test]
    public void An_app_that_warns_about_the_wildcard_host_itself_switches_the_library_warning_off()
    {
        new KcHostingOptions().WarnOnWildcardAllowedHosts.ShouldBeTrue();
        var local = new KcHostingOptions { LocalHostFilteringEnabled = false, WarnOnWildcardAllowedHosts = false };

        KcHostingWarnings.Find(local, "localhost;*").ShouldBeEmpty();
    }

    private static IReadOnlyList<string> Problems(KcHostingOptions options, string? allowedHosts, KcListeners? listeners = null) =>
        KcHostingConfigurationCheck.FindProblems(options, listeners ?? Tcp, allowedHosts, isDevelopment: false, hasWebServer: true);

    private static KcHostingOptions Server() => new()
    {
        Mode = KcHostingMode.Server,
        PublicOrigin = PublicOrigin,
        TrustedProxyNetwork = ProxyNetwork,
    };
}
