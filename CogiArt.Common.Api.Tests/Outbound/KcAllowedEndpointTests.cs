// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Core.Outbound;
using CogiArt.Common.Api.Tests.Integration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Outbound;

/// <summary>
/// The allow-list entries of the outbound address guard: host names, addresses (an IPv6 address with a port in brackets) and CIDR
/// networks without a port parse; a port must match; malformed entries are refused when the options are validated.
/// </summary>
[TestFixture]
public class KcAllowedEndpointTests
{
    [TestCase("localhost:11434", "localhost", 11434, true)]
    [TestCase("localhost:11434", "LOCALHOST", 11434, true)]
    [TestCase("localhost:11434", "localhost", 5432, false)]
    [TestCase("ollama.lan", "ollama.lan", 5432, true)]
    [TestCase("ollama.lan", "other.lan", 11434, false)]
    public void A_host_name_entry_matches_the_request_host_and_port(string entry, string host, int port, bool matches)
    {
        KcAllowedEndpoint.TryParse(entry, out var endpoint).ShouldBeTrue();
        endpoint!.MatchesHost(host, port).ShouldBe(matches);
    }

    [TestCase("192.168.1.20:11434", "192.168.1.20", 11434, true)]
    [TestCase("192.168.1.20:11434", "192.168.1.20", 5432, false)]
    [TestCase("192.168.1.20:11434", "::ffff:192.168.1.20", 11434, true)]
    [TestCase("192.168.1.20", "192.168.1.21", 11434, false)]
    [TestCase("[fd00::5]:11434", "fd00::5", 11434, true)]
    [TestCase("fd00::5", "fd00::5", 1, true)]
    [TestCase("10.0.5.0/24", "10.0.5.77", 80, true)]
    [TestCase("10.0.5.0/24", "10.0.6.1", 80, false)]
    [TestCase("fd00::/8", "fd12::1", 80, true)]
    public void An_address_or_network_entry_matches_resolved_addresses(string entry, string address, int port, bool matches)
    {
        KcAllowedEndpoint.TryParse(entry, out var endpoint).ShouldBeTrue();
        endpoint!.MatchesAddress(IPAddress.Parse(address), port).ShouldBe(matches);
    }

    [TestCase("")]
    [TestCase("   ")]
    [TestCase("host:0")]
    [TestCase("host:70000")]
    [TestCase("host:abc")]
    [TestCase("10.0.0.0/33")]
    [TestCase("[fd00::5")]
    [TestCase("[fd00::5]x")]
    [TestCase("http://ollama.lan")]
    [TestCase("bad host")]
    public void A_malformed_entry_is_refused(string entry) => KcAllowedEndpoint.TryParse(entry, out _).ShouldBeFalse();

    [Test]
    public void The_options_validation_refuses_a_malformed_entry()
    {
        using var services = new ServiceCollection()
            .AddLogging()
            .AddCogiArtCommon<PreferencesOnlyTestDbContext>(options =>
            {
                options.Speech.Enabled = false;
                options.OutboundAddressGuard.AllowedPrivateEndpoints = ["host:0"];
            })
            .BuildServiceProvider();

        Should.Throw<OptionsValidationException>(() => services.GetRequiredService<IOptions<CogiArtCommonOptions>>().Value)
            .Message.ShouldContain(KcOutboundAddressGuardOptions.InvalidEndpointMessage);
    }
}
