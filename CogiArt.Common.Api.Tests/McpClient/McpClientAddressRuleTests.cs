// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.McpClient.Address;
using Shouldly;

namespace CogiArt.Common.Api.Tests.McpClient;

/// <summary>
/// The save-time address rule: plain http only to this computer, https only to listed hosts, no user info, query or fragment, never the
/// app's own port or origin; the path is kept as entered.
/// </summary>
[TestFixture]
public class McpClientAddressRuleTests
{
    [TestCase("http://127.0.0.1:5095/mcp")]
    [TestCase("http://localhost:5095/mcp")]
    [TestCase("http://[::1]:5095/mcp")]
    public void Plain_http_is_refused_in_server_mode_and_kept_on_a_computer(string address)
    {
        McpClientAddressRule.Check(address, Hosts, Self, out _, refusePlainHttp: true).ShouldBe(McpClientAddressCheck.HttpRefused);
        McpClientAddressRule.Check(address, Hosts, Self, out _).ShouldBe(McpClientAddressCheck.Ok);
    }

    private static readonly string[] Hosts = ["apps.lan", "192.168.1.5"];
    private static readonly McpClientSelfAddresses Self = new([5000], ["https://self.lan"]);

    [TestCase("http://127.0.0.1:5080/mcp", "http://127.0.0.1:5080/mcp")]
    [TestCase("http://localhost:5080/mcp", "http://localhost:5080/mcp")]
    [TestCase("http://127.1.2.3:5080/mcp", "http://127.1.2.3:5080/mcp")]
    [TestCase("http://[::1]:5080/mcp", "http://[::1]:5080/mcp")]
    [TestCase(" https://apps.lan/mcp ", "https://apps.lan/mcp")]
    [TestCase("https://192.168.1.5:8443/mcp", "https://192.168.1.5:8443/mcp")]
    public void A_usable_address_is_kept_as_entered(string address, string expected)
    {
        McpClientAddressRule.Check(address, Hosts, Self, out var normalized).ShouldBe(McpClientAddressCheck.Ok);
        normalized.ShouldBe(expected);
    }

    [TestCase("http://user:secret@127.0.0.1:5080/mcp")]
    [TestCase("http://127.0.0.1:5080/mcp?key=1")]
    [TestCase("http://127.0.0.1:5080/mcp#x")]
    [TestCase("ftp://127.0.0.1/mcp")]
    [TestCase("127.0.0.1:5080/mcp")]
    [TestCase("")]
    [TestCase(null)]
    public void A_malformed_address_is_refused(string? address) =>
        McpClientAddressRule.Check(address, Hosts, Self, out _).ShouldBe(McpClientAddressCheck.Invalid);

    [TestCase("http://192.168.1.5:5080/mcp")]
    [TestCase("http://apps.lan/mcp")]
    [TestCase("http://localhost.example.org/mcp")]
    [TestCase("http://10.0.0.1/mcp")]
    public void Plain_http_beyond_this_computer_is_refused(string address) =>
        McpClientAddressRule.Check(address, Hosts, Self, out _).ShouldBe(McpClientAddressCheck.NotLoopback);

    [TestCase("https://other.lan/mcp")]
    [TestCase("https://example.org/mcp")]
    public void Https_to_an_unlisted_host_is_refused(string address) =>
        McpClientAddressRule.Check(address, Hosts, Self, out _).ShouldBe(McpClientAddressCheck.HostNotAllowed);

    [TestCase("http://127.0.0.1:5000/mcp")]
    [TestCase("http://localhost:5000/api/other")]
    [TestCase("https://self.lan/mcp")]
    public void The_apps_own_address_is_refused(string address) =>
        McpClientAddressRule.Check(address, ["self.lan"], Self, out _).ShouldBe(McpClientAddressCheck.IsSelf);

    [Test]
    public void A_url_longer_than_the_column_is_refused() =>
        McpClientAddressRule.Check("http://127.0.0.1:5080/" + new string('a', 400), Hosts, Self, out _).ShouldBe(McpClientAddressCheck.Invalid);
}
