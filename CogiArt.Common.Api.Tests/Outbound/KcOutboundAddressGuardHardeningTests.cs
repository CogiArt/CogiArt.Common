// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Core.Outbound;
using CogiArt.Common.Api.Llm.Clients;
using CogiArt.Common.Api.Tests.McpClient;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Outbound;

/// <summary>
/// The hardening of the outbound address guard after its security review: a primary handler the app swaps in later is refused, a
/// host-name entry never opens link-local, unspecified, multicast or reserved addresses, IPv6 transition forms and special-purpose IPv4
/// ranges are refused, literal address spellings are refused, host names are compared without a trailing dot and in their IDN form,
/// the start warns about loose allow-list entries, and the start check leaves the customizer's handler alone.
/// </summary>
[TestFixture]
public class KcOutboundAddressGuardHardeningTests
{
    private const string Answer = "HTTP/1.1 204 No Content\r\nContent-Length: 0\r\nConnection: close\r\n\r\n";

    private static readonly string[] GuardedNames =
        [LlmHttpClientNames.Llm, LlmHttpClientNames.Sync, LlmHttpClientNames.Discovery, LlmHttpClientNames.CloudStt];

    [Test]
    public void With_the_guard_on_a_primary_handler_the_app_registers_later_is_refused()
    {
        using var services = ServicesWithLaterAppHandler(enabled: true);
        var factory = services.GetRequiredService<IHttpClientFactory>();

        foreach (var name in GuardedNames)
        {
            Should.Throw<InvalidOperationException>(() => factory.CreateClient(name), name)
                .Message.ShouldBe(KcOutboundAddressGuardOptions.ReplacedPrimaryHandlerMessage, name);
        }
    }

    [Test]
    public void With_the_guard_off_a_primary_handler_the_app_registers_later_is_used_as_before()
    {
        using var services = ServicesWithLaterAppHandler(enabled: false);

        Should.NotThrow(() => services.GetRequiredService<IHttpClientFactory>().CreateClient(LlmHttpClientNames.Llm));
    }

    [Test]
    public void With_the_guard_on_the_library_clients_are_built_through_the_factory()
    {
        using var services = Services(enabled: true);
        var factory = services.GetRequiredService<IHttpClientFactory>();

        foreach (var name in GuardedNames)
        {
            Should.NotThrow(() => factory.CreateClient(name), name);
        }
    }

    [TestCase("169.254.169.254")]
    [TestCase("fe80::1")]
    [TestCase("0.0.0.0")]
    [TestCase("::")]
    [TestCase("224.0.0.1")]
    [TestCase("ff02::1")]
    [TestCase("240.0.0.1")]
    [TestCase("168.63.129.16")]
    public async Task A_host_name_entry_never_opens_an_always_internal_address(string address)
    {
        using var client = GuardClient(["meta.lan:80", "meta.lan"], _ => [IPAddress.Parse(address)]);

        var failure = await Should.ThrowAsync<HttpRequestException>(() => client.GetAsync("http://meta.lan/"));

        failure.InnerException.ShouldBeOfType<KcOutboundAddressRefusedException>();
    }

    [Test]
    public async Task An_explicit_address_entry_does_open_a_link_local_address()
    {
        using var client = GuardClient(["169.254.10.10:9"], _ => [IPAddress.Parse("169.254.10.10")]);
        using var timeout = new CancellationTokenSource(TimeSpan.FromMilliseconds(500));

        var failure = await Should.ThrowAsync<Exception>(() => client.GetAsync("http://box.lan:9/", timeout.Token));

        KcOutboundAddressRefusedException.IsIn(failure).ShouldBeFalse();
    }

    [TestCase("::7f00:1")]
    [TestCase("::a00:5")]
    [TestCase("::ffff:0:7f00:1")]
    [TestCase("2002:7f00:1::1")]
    [TestCase("2001:0:4136:e378:8000:63bf:3fff:fdd2")]
    [TestCase("64:ff9b:1::a00:5")]
    [TestCase("192.0.0.8")]
    [TestCase("198.18.0.1")]
    [TestCase("198.19.255.1")]
    [TestCase("192.88.99.1")]
    [TestCase("168.63.129.16")]
    public void Transition_forms_and_special_purpose_ranges_are_refused(string address) =>
        KcAddressRanges.Restricted(IPAddress.Parse(address)).ShouldNotBeNull();

    [TestCase("168.63.129.17")]
    [TestCase("198.20.0.1")]
    [TestCase("192.0.1.1")]
    [TestCase("2001:db8::1")]
    [TestCase("2a00:1450:4001::1")]
    [TestCase("8.8.8.8")]
    public void Public_neighbours_of_the_refused_ranges_pass(string address) =>
        KcAddressRanges.Restricted(IPAddress.Parse(address)).ShouldBeNull();

    [TestCase("http://127.1/")]
    [TestCase("http://0x7f.1/")]
    [TestCase("http://2130706433/")]
    [TestCase("http://[::127.0.0.1]/")]
    [TestCase("http://[::ffff:7f00:1]/")]
    [TestCase("http://[fe80::1%251]/")]
    [TestCase("http://[fe80::1%25eth0]/")]
    public async Task Literal_address_spellings_are_refused(string url)
    {
        using var client = GuardClient([], _ => [IPAddress.Parse("203.0.113.9")]);

        var failure = await Should.ThrowAsync<HttpRequestException>(() => client.GetAsync(url));

        failure.InnerException.ShouldBeOfType<KcOutboundAddressRefusedException>();
    }

    [TestCase("localhost", "localhost.")]
    [TestCase("LOCALHOST.", "localhost")]
    [TestCase("müller.lan", "xn--mller-kva.lan")]
    [TestCase("xn--mller-kva.lan.", "müller.lan")]
    public async Task Host_names_match_without_a_trailing_dot_and_in_their_idn_form(string entry, string requestHost)
    {
        await using var server = new RawLoopbackServer(Answer);
        using var client = GuardClient([$"{entry}:{server.Port}"], _ => [IPAddress.Loopback]);

        using var response = await client.GetAsync($"http://{requestHost}:{server.Port}/");

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Test]
    public void The_start_warns_about_entries_without_a_port_and_very_broad_networks()
    {
        var options = new KcOutboundAddressGuardOptions
        {
            Enabled = true,
            AllowedPrivateEndpoints =
                ["ollama.lan", "10.1.2.3", "localhost:11434", "[fd00::5]:11434", "192.168.1.0/24", "10.0.0.0/8", "0.0.0.0/0", "fd00::/16", "::/0", "fd00::/48"],
        };

        options.FindWarnings().ShouldBe(
        [
            string.Format(KcOutboundAddressGuardOptions.EntryWithoutPortWarning, "ollama.lan"),
            string.Format(KcOutboundAddressGuardOptions.EntryWithoutPortWarning, "10.1.2.3"),
            string.Format(KcOutboundAddressGuardOptions.BroadNetworkWarning, "10.0.0.0/8"),
            string.Format(KcOutboundAddressGuardOptions.BroadNetworkWarning, "0.0.0.0/0"),
            string.Format(KcOutboundAddressGuardOptions.BroadNetworkWarning, "fd00::/16"),
            string.Format(KcOutboundAddressGuardOptions.BroadNetworkWarning, "::/0"),
        ]);
    }

    [Test]
    public async Task The_start_check_leaves_a_shared_handler_of_the_customizer_usable()
    {
        await using var server = new RawLoopbackServer(Answer);
        var shared = new SocketsHttpHandler { UseProxy = false };
        using var services = Services(enabled: true, new SharedCustomizer(shared));
        var check = services.GetServices<IHostedService>().OfType<OutboundAddressGuardStartCheck>().Single();

        await check.StartAsync(CancellationToken.None);
        using var client = new HttpClient(shared, disposeHandler: false);
        using var response = await client.GetAsync($"http://127.0.0.1:{server.Port}/");

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        shared.ConnectCallback.ShouldBeNull();
    }

    private static HttpClient GuardClient(IList<string> allowed, Func<string, IPAddress[]> resolve)
    {
        var guard = new KcOutboundAddressGuard(
            new KcOutboundAddressGuardOptions { Enabled = true, AllowedPrivateEndpoints = allowed },
            resolve: (host, _) => Task.FromResult(resolve(host)));
        return new HttpClient(guard.Apply(LlmHttpClientNames.Llm, new SocketsHttpHandler { AllowAutoRedirect = false, UseProxy = false }));
    }

    private static ServiceProvider Services(bool enabled, ILlmHttpClientCustomizer? customizer = null)
    {
        var services = new ServiceCollection().AddLogging();
        services.AddOptions<CogiArtCommonOptions>().Configure(options => options.OutboundAddressGuard.Enabled = enabled);
        if (customizer is not null)
        {
            services.AddSingleton(customizer);
        }

        services.AddCogiArtCommonLlmHttpClients();
        return services.BuildServiceProvider();
    }

    private static ServiceProvider ServicesWithLaterAppHandler(bool enabled)
    {
        var services = new ServiceCollection().AddLogging();
        services.AddOptions<CogiArtCommonOptions>().Configure(options => options.OutboundAddressGuard.Enabled = enabled);
        services.AddCogiArtCommonLlmHttpClients();
        foreach (var name in GuardedNames)
        {
            services.AddHttpClient(name).ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { UseProxy = false });
        }

        return services.BuildServiceProvider();
    }

    private sealed class SharedCustomizer(HttpMessageHandler shared) : ILlmHttpClientCustomizer
    {
        public HttpMessageHandler? CreatePrimaryHandler(string clientName, IServiceProvider services) => shared;

        public IReadOnlyList<DelegatingHandler> CreateHandlers(string clientName, IServiceProvider services) => [];

        public bool IsRefusedDestination(Exception exception) => false;
    }
}
