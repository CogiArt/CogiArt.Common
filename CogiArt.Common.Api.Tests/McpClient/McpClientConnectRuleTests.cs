// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.Extensions.DependencyInjection;
using CogiArt.Common.Api.Hosting;
using CogiArt.Common.Api.Core;
using System.Net;
using CogiArt.Common.Api.McpClient.Address;
using CogiArt.Common.Api.McpClient.Remote;
using Shouldly;

namespace CogiArt.Common.Api.Tests.McpClient;

/// <summary>
/// The connect-time rule (DNS rebinding): a name is resolved once and every resolved address must be loopback for http, loopback or
/// private for https; a name that resolves elsewhere is refused before any byte is sent, a loopback literal connects.
/// </summary>
[TestFixture]
public class McpClientConnectRuleTests
{
    private const string Answer = "HTTP/1.1 204 No Content\r\nContent-Length: 0\r\nConnection: close\r\n\r\n";

    [Test]
    public async Task A_loopback_address_connects()
    {
        await using var server = new RawLoopbackServer(Answer);
        using var client = Client(_ => [IPAddress.Loopback]);

        using var response = await client.GetAsync(server.Url());

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Test]
    public async Task Localhost_resolving_to_a_lan_address_is_refused_before_any_byte()
    {
        await using var server = new RawLoopbackServer(Answer);
        using var client = Client(_ => [IPAddress.Parse("192.168.1.5")]);

        var failure = await Should.ThrowAsync<HttpRequestException>(() => client.GetAsync($"http://localhost:{server.Port}/mcp"));

        failure.InnerException.ShouldBeOfType<McpClientAddressRefusedException>();
        server.Requests.ShouldBe(0);
    }

    [Test]
    public async Task A_name_with_one_bad_address_among_good_ones_is_refused()
    {
        using var client = Client(_ => [IPAddress.Loopback, IPAddress.Parse("203.0.113.9")]);

        var failure = await Should.ThrowAsync<HttpRequestException>(() => client.GetAsync("http://localhost:1/mcp"));

        failure.InnerException.ShouldBeOfType<McpClientAddressRefusedException>();
    }

    [TestCase("127.0.0.1", false, true)]
    [TestCase("::1", false, true)]
    [TestCase("::ffff:127.0.0.1", false, true)]
    [TestCase("192.168.1.5", false, false)]
    [TestCase("192.168.1.5", true, true)]
    [TestCase("10.1.2.3", true, true)]
    [TestCase("172.16.0.1", true, true)]
    [TestCase("172.32.0.1", true, false)]
    [TestCase("100.64.0.1", true, true)]
    [TestCase("fd00::5", true, true)]
    [TestCase("fe80::1", true, true)]
    [TestCase("203.0.113.9", true, false)]
    [TestCase("8.8.8.8", true, false)]
    [TestCase("2001:db8::1", true, false)]
    public void The_address_table(string address, bool https, bool allowed) =>
        McpClientConnectRule.IsAllowed(IPAddress.Parse(address), https).ShouldBe(allowed);

    [TestCase("127.0.0.1", true)]
    [TestCase("::1", true)]
    [TestCase("192.168.1.5", false)]
    [TestCase("10.1.2.3", false)]
    [TestCase("203.0.113.9", false)]
    public void With_hosts_on_this_machine_an_https_name_must_resolve_to_loopback(string address, bool allowed) =>
        McpClientConnectRule.IsAllowed(IPAddress.Parse(address), https: true, httpsOnThisMachine: true).ShouldBe(allowed);

    [Test]
    public async Task With_hosts_on_this_machine_a_name_resolving_into_the_network_is_refused_at_connect()
    {
        var rule = new McpClientConnectRule((_, _) => Task.FromResult(new[] { IPAddress.Parse("192.168.1.5") }), httpsOnThisMachine: true);
        using var client = new HttpClient(McpClientHttpClientSetup.PrimaryHandler(rule.ConnectAsync));

        var failure = await Should.ThrowAsync<HttpRequestException>(() => client.GetAsync("https://apps.example.org:1/mcp"));

        failure.InnerException.ShouldBeOfType<McpClientAddressRefusedException>();
    }

    [TestCase(443, true, true, true)]
    [TestCase(8443, true, true, false)]
    [TestCase(5432, true, true, false)]
    [TestCase(8443, true, false, true)]
    [TestCase(5090, false, true, true)]
    public void With_hosts_on_this_machine_https_goes_to_the_proxy_port_only(int port, bool https, bool onThisMachine, bool allowed) =>
        McpClientConnectRule.IsAllowedPort(port, https, onThisMachine).ShouldBe(allowed);

    [Test]
    public async Task With_hosts_on_this_machine_another_port_is_refused_at_connect()
    {
        var rule = new McpClientConnectRule((_, _) => Task.FromResult(new[] { IPAddress.Loopback }), httpsOnThisMachine: true);
        using var client = new HttpClient(McpClientHttpClientSetup.PrimaryHandler(rule.ConnectAsync));

        var failure = await Should.ThrowAsync<HttpRequestException>(() => client.GetAsync("https://apps.example.org:8443/mcp"));

        failure.InnerException.ShouldBeOfType<McpClientAddressRefusedException>();
    }

    [Test]
    public async Task In_server_mode_plain_http_is_not_connected_even_to_loopback()
    {
        using var client = Client(_ => [IPAddress.Loopback], refusePlainHttp: true);

        var failure = await Should.ThrowAsync<HttpRequestException>(() => client.GetAsync("http://localhost:1/mcp"));

        failure.InnerException.ShouldBeOfType<McpClientAddressRefusedException>();
    }

    [Test]
    public async Task The_registered_client_refuses_plain_http_in_server_mode()
    {
        var services = new ServiceCollection().AddLogging().AddMcpClientHttpClient();
        services.Configure<CogiArtCommonOptions>(options => options.Hosting.Mode = KcHostingMode.Server);
        await using var provider = services.BuildServiceProvider();
        using var client = provider.GetRequiredService<IHttpClientFactory>().CreateClient(McpClientHttpClientNames.Remote);

        var failure = await Should.ThrowAsync<HttpRequestException>(() => client.GetAsync("http://127.0.0.1:1/mcp"));

        failure.InnerException.ShouldBeOfType<McpClientAddressRefusedException>();
    }

    private static HttpClient Client(Func<string, IPAddress[]> resolve, bool refusePlainHttp = false)
    {
        var rule = new McpClientConnectRule((host, _) => Task.FromResult(resolve(host)), refusePlainHttp: refusePlainHttp);
        return new HttpClient(McpClientHttpClientSetup.PrimaryHandler(rule.ConnectAsync));
    }
}
