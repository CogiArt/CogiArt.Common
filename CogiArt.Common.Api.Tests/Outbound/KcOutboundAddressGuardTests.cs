// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Core.Outbound;
using CogiArt.Common.Api.Hosting;
using CogiArt.Common.Api.Llm.Clients;
using CogiArt.Common.Api.Speech.Cleanup;
using CogiArt.Common.Api.Speech.Stt;
using CogiArt.Common.Api.Tests.McpClient;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http;
using Microsoft.Extensions.Options;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Outbound;

/// <summary>
/// The opt-in outbound address guard of the model and cloud speech clients: off by default in both hosting modes (no connect step,
/// local and LAN models reachable as before); on, it refuses loopback, link-local (cloud metadata), private and other internal
/// addresses at connect time, also behind a name and after a rebinding, unless the allow-list lets the endpoint through; the local
/// speech and cleanup clients are never guarded.
/// </summary>
[TestFixture]
public class KcOutboundAddressGuardTests
{
    private const string Answer = "HTTP/1.1 204 No Content\r\nContent-Length: 0\r\nConnection: close\r\n\r\n";

    private static readonly string[] GuardedNames =
        [LlmHttpClientNames.Llm, LlmHttpClientNames.Sync, LlmHttpClientNames.Discovery, LlmHttpClientNames.CloudStt];

    [TestCase(KcHostingMode.Local)]
    [TestCase(KcHostingMode.Server)]
    public void By_default_no_client_gets_a_connect_step_in_either_mode(KcHostingMode mode)
    {
        using var services = Services(options => options.Hosting.Mode = mode);

        foreach (var name in GuardedNames)
        {
            Build(services, name).PrimaryHandler.ShouldBeOfType<SocketsHttpHandler>(name).ConnectCallback.ShouldBeNull(name);
        }
    }

    [Test]
    public async Task By_default_a_local_model_on_loopback_is_reached_in_the_local_mode()
    {
        await using var server = new RawLoopbackServer(Answer);
        using var services = Services(options => options.Hosting.Mode = KcHostingMode.Local);
        using var client = services.GetRequiredService<IHttpClientFactory>().CreateClient(LlmHttpClientNames.Llm);

        using var response = await client.GetAsync($"http://127.0.0.1:{server.Port}/v1/models");
        using var byName = await client.GetAsync($"http://localhost:{server.Port}/v1/models");

        (response.StatusCode, byName.StatusCode).ShouldBe((HttpStatusCode.NoContent, HttpStatusCode.NoContent));
    }

    [Test]
    public void With_the_guard_on_every_guarded_client_gets_the_connect_step_and_follows_no_redirect()
    {
        using var services = Services(options => options.OutboundAddressGuard.Enabled = true);

        foreach (var name in GuardedNames)
        {
            var handler = Build(services, name).PrimaryHandler.ShouldBeOfType<SocketsHttpHandler>(name);
            handler.ConnectCallback.ShouldNotBeNull(name);
            handler.AllowAutoRedirect.ShouldBeFalse(name);
        }
    }

    [Test]
    public void The_local_speech_and_cleanup_clients_are_never_guarded()
    {
        using var services = Services(options => options.OutboundAddressGuard.Enabled = true);

        foreach (var name in new[] { LocalSttContract.HttpClientName, LocalCleanupContract.HttpClientName })
        {
            Build(services, name).PrimaryHandler.ShouldBeOfType<SocketsHttpHandler>(name).ConnectCallback.ShouldBeNull(name);
        }
    }

    [Test]
    public async Task With_the_guard_on_a_loopback_model_is_refused_before_any_byte()
    {
        await using var server = new RawLoopbackServer(Answer);
        using var services = Services(options => options.OutboundAddressGuard.Enabled = true);
        using var client = services.GetRequiredService<IHttpClientFactory>().CreateClient(LlmHttpClientNames.Llm);

        var literal = await Should.ThrowAsync<HttpRequestException>(() => client.GetAsync($"http://127.0.0.1:{server.Port}/v1/models"));
        var byName = await Should.ThrowAsync<HttpRequestException>(() => client.GetAsync($"http://localhost:{server.Port}/v1/models"));

        literal.InnerException.ShouldBeOfType<KcOutboundAddressRefusedException>();
        byName.InnerException.ShouldBeOfType<KcOutboundAddressRefusedException>();
        server.Requests.ShouldBe(0);
    }

    [TestCase("169.254.169.254")]
    [TestCase("10.0.0.5")]
    [TestCase("172.20.1.1")]
    [TestCase("192.168.1.20")]
    [TestCase("100.64.0.1")]
    [TestCase("0.0.0.0")]
    [TestCase("224.0.0.1")]
    [TestCase("255.255.255.255")]
    [TestCase("::1")]
    [TestCase("fe80::1")]
    [TestCase("fd00::5")]
    [TestCase("::ffff:169.254.169.254")]
    [TestCase("::ffff:10.0.0.5")]
    [TestCase("64:ff9b::a9fe:a9fe")]
    public async Task With_the_guard_on_a_name_resolving_to_an_internal_address_is_refused(string address)
    {
        using var client = GuardClient([], _ => [IPAddress.Parse(address)]);

        var failure = await Should.ThrowAsync<HttpRequestException>(() => client.GetAsync("http://model.example:11434/v1/models"));

        failure.InnerException.ShouldBeOfType<KcOutboundAddressRefusedException>();
        failure.InnerException!.Message.ShouldBe(KcOutboundAddressRefusedException.RefusedMessage);
    }

    [Test]
    public async Task A_literal_cloud_metadata_address_is_refused()
    {
        using var client = GuardClient([], _ => throw new InvalidOperationException("a literal is never resolved"));

        var failure = await Should.ThrowAsync<HttpRequestException>(() => client.GetAsync("http://169.254.169.254/latest/meta-data/"));

        failure.InnerException.ShouldBeOfType<KcOutboundAddressRefusedException>();
    }

    [Test]
    public async Task A_name_with_one_internal_address_among_public_ones_is_refused()
    {
        using var client = GuardClient([], _ => [IPAddress.Parse("203.0.113.9"), IPAddress.Parse("10.0.0.5")]);

        var failure = await Should.ThrowAsync<HttpRequestException>(() => client.GetAsync("http://model.example/v1/models"));

        failure.InnerException.ShouldBeOfType<KcOutboundAddressRefusedException>();
    }

    [Test]
    public async Task An_allow_listed_host_name_with_its_port_is_reached()
    {
        await using var server = new RawLoopbackServer(Answer);
        using var client = GuardClient([$"ollama.lan:{server.Port}"], _ => [IPAddress.Loopback]);

        using var response = await client.GetAsync($"http://ollama.lan:{server.Port}/v1/models");

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Test]
    public async Task An_allow_listed_address_or_network_is_reached_and_another_port_is_not()
    {
        await using var server = new RawLoopbackServer(Answer);
        using var byAddress = GuardClient([$"127.0.0.1:{server.Port}"], _ => [IPAddress.Loopback]);
        using var byNetwork = GuardClient(["127.0.0.0/8"], _ => [IPAddress.Loopback]);

        using var first = await byAddress.GetAsync($"http://127.0.0.1:{server.Port}/v1/models");
        using var second = await byNetwork.GetAsync($"http://model.example:{server.Port}/v1/models");
        var otherPort = await Should.ThrowAsync<HttpRequestException>(() => byAddress.GetAsync($"http://127.0.0.1:{server.Port + 1}/"));

        (first.StatusCode, second.StatusCode).ShouldBe((HttpStatusCode.NoContent, HttpStatusCode.NoContent));
        otherPort.InnerException.ShouldBeOfType<KcOutboundAddressRefusedException>();
    }

    [Test]
    public async Task A_host_name_entry_does_not_allow_another_name_or_port()
    {
        using var client = GuardClient(["ollama.lan:11434"], _ => [IPAddress.Parse("192.168.1.20")]);

        var otherName = await Should.ThrowAsync<HttpRequestException>(() => client.GetAsync("http://db.lan:11434/"));
        var otherPort = await Should.ThrowAsync<HttpRequestException>(() => client.GetAsync("http://ollama.lan:5432/"));

        otherName.InnerException.ShouldBeOfType<KcOutboundAddressRefusedException>();
        otherPort.InnerException.ShouldBeOfType<KcOutboundAddressRefusedException>();
    }

    [Test]
    public async Task A_name_rebound_from_an_allowed_to_a_metadata_address_is_refused_on_the_next_connection()
    {
        await using var server = new RawLoopbackServer(Answer);
        var answers = new Queue<IPAddress>([IPAddress.Loopback, IPAddress.Parse("169.254.169.254")]);
        var resolutions = 0;
        using var client = GuardClient([$"127.0.0.1:{server.Port}"], _ =>
        {
            resolutions++;
            return [answers.Dequeue()];
        });

        using var first = await client.GetAsync($"http://model.example:{server.Port}/v1/models");
        var second = await Should.ThrowAsync<HttpRequestException>(() => client.GetAsync($"http://model.example:{server.Port}/v1/models"));

        first.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        second.InnerException.ShouldBeOfType<KcOutboundAddressRefusedException>();
        (resolutions, server.Requests).ShouldBe((2, 1));
    }

    [Test]
    public void With_the_guard_on_an_app_handler_the_guard_cannot_check_fails_closed()
    {
        using var services = Services(
            options => options.OutboundAddressGuard.Enabled = true,
            new PrimaryCustomizer(new FuncHttpMessageHandler((_, _) => Task.FromResult(new HttpResponseMessage()))));

        Should.Throw<InvalidOperationException>(() => Build(services, LlmHttpClientNames.Llm))
            .Message.ShouldBe(KcOutboundAddressGuardOptions.ForeignPrimaryHandlerMessage);
    }

    [Test]
    public void With_the_guard_on_an_app_sockets_handler_without_a_connect_step_gets_the_guard()
    {
        var own = new SocketsHttpHandler { AllowAutoRedirect = false, UseProxy = false };
        using var services = Services(options => options.OutboundAddressGuard.Enabled = true, new PrimaryCustomizer(own));

        Build(services, LlmHttpClientNames.Llm).PrimaryHandler.ShouldBeSameAs(own);
        own.ConnectCallback.ShouldNotBeNull();
    }

    [Test]
    public void With_the_guard_on_an_app_sockets_handler_with_a_proxy_or_its_own_connect_step_fails_closed()
    {
        using var proxied = Services(
            options => options.OutboundAddressGuard.Enabled = true, new PrimaryCustomizer(new SocketsHttpHandler { UseProxy = true }));
        using var ownStep = Services(
            options => options.OutboundAddressGuard.Enabled = true,
            new PrimaryCustomizer(new SocketsHttpHandler { UseProxy = false, ConnectCallback = (_, _) => ValueTask.FromResult<Stream>(Stream.Null) }));

        Should.Throw<InvalidOperationException>(() => Build(proxied, LlmHttpClientNames.Llm));
        Should.Throw<InvalidOperationException>(() => Build(ownStep, LlmHttpClientNames.Llm));
    }

    [Test]
    public async Task With_the_guard_on_an_unguardable_app_handler_stops_the_start()
    {
        using var services = Services(
            options => options.OutboundAddressGuard.Enabled = true,
            new FreshPrimaryCustomizer(() => new FuncHttpMessageHandler((_, _) => Task.FromResult(new HttpResponseMessage()))));
        using var off = Services(
            options => options.OutboundAddressGuard.Enabled = false,
            new FreshPrimaryCustomizer(() => new FuncHttpMessageHandler((_, _) => Task.FromResult(new HttpResponseMessage()))));
        using var fine = Services(
            options => options.OutboundAddressGuard.Enabled = true, new FreshPrimaryCustomizer(() => new SocketsHttpHandler { UseProxy = false }));

        var failure = await Should.ThrowAsync<InvalidOperationException>(() => StartCheck(services).StartAsync(CancellationToken.None));
        await StartCheck(off).StartAsync(CancellationToken.None);
        await StartCheck(fine).StartAsync(CancellationToken.None);

        failure.Message.ShouldBe(KcOutboundAddressGuardOptions.ForeignPrimaryHandlerMessage);
    }

    [Test]
    public void The_library_default_handler_is_guardable() =>
        KcOutboundAddressGuard.CanGuard(new SocketsHttpHandler { UseProxy = false }).ShouldBeTrue();

    [Test]
    public void With_the_guard_off_an_app_handler_is_used_unchanged()
    {
        var own = new FuncHttpMessageHandler((_, _) => Task.FromResult(new HttpResponseMessage()));
        using var services = Services(options => options.OutboundAddressGuard.Enabled = false, new PrimaryCustomizer(own));

        Build(services, LlmHttpClientNames.Llm).PrimaryHandler.ShouldBeSameAs(own);
    }

    [Test]
    public void The_refusal_is_reported_with_its_fixed_text()
    {
        var failure = new HttpRequestException("wrapped", new KcOutboundAddressRefusedException());

        LlmProviderErrorTexts.ForException(failure).ShouldBe(KcOutboundAddressRefusedException.RefusedMessage);
        KcOutboundAddressRefusedException.IsIn(failure).ShouldBeTrue();
        KcOutboundAddressRefusedException.IsIn(new HttpRequestException("other")).ShouldBeFalse();
        new KcOutboundAddressRefusedException().ShouldNotBeAssignableTo<IOException>();
    }

    [TestCase(KcHostingMode.Server, true, null, true)]
    [TestCase(KcHostingMode.Server, true, true, false)]
    [TestCase(KcHostingMode.Server, true, false, false)]
    [TestCase(KcHostingMode.Server, false, null, false)]
    [TestCase(KcHostingMode.Local, true, null, false)]
    public void The_server_mode_warns_only_while_the_app_has_not_decided(KcHostingMode mode, bool llm, bool? enabled, bool warns)
    {
        var options = new CogiArtCommonOptions();
        options.Hosting.Mode = mode;
        options.Llm.Enabled = llm;
        options.OutboundAddressGuard.Enabled = enabled;

        KcHostingStartCheckService.IsOutboundGuardUndecided(options.Hosting, options).ShouldBe(warns);
    }

    private static HttpClient GuardClient(IList<string> allowed, Func<string, IPAddress[]> resolve)
    {
        var guard = new KcOutboundAddressGuard(
            new KcOutboundAddressGuardOptions { Enabled = true, AllowedPrivateEndpoints = allowed },
            resolve: (host, _) => Task.FromResult(resolve(host)));
        return new HttpClient(guard.Apply(LlmHttpClientNames.Llm, new SocketsHttpHandler { AllowAutoRedirect = false, UseProxy = false }));
    }

    private static ServiceProvider Services(Action<CogiArtCommonOptions> configure, ILlmHttpClientCustomizer? customizer = null)
    {
        var services = new ServiceCollection().AddLogging();
        services.AddOptions<CogiArtCommonOptions>().Configure(configure);
        if (customizer is not null)
        {
            services.AddSingleton(customizer);
        }

        services.AddCogiArtCommonLlmHttpClients();
        services.AddLocalSttHttpClient();
        services.AddLocalCleanupHttpClient();
        return services.BuildServiceProvider();
    }

    private static HttpMessageHandlerBuilder Build(IServiceProvider services, string name)
    {
        var options = services.GetRequiredService<IOptionsMonitor<HttpClientFactoryOptions>>().Get(name);
        var builder = services.GetRequiredService<HttpMessageHandlerBuilder>();
        builder.Name = name;
        foreach (var action in options.HttpMessageHandlerBuilderActions)
        {
            action(builder);
        }

        return builder;
    }

    private static OutboundAddressGuardStartCheck StartCheck(IServiceProvider services) =>
        services.GetServices<Microsoft.Extensions.Hosting.IHostedService>().OfType<OutboundAddressGuardStartCheck>().Single();

    private sealed class FreshPrimaryCustomizer(Func<HttpMessageHandler> create) : ILlmHttpClientCustomizer
    {
        public HttpMessageHandler? CreatePrimaryHandler(string clientName, IServiceProvider services) => create();

        public IReadOnlyList<DelegatingHandler> CreateHandlers(string clientName, IServiceProvider services) => [];

        public bool IsRefusedDestination(Exception exception) => false;
    }

    private sealed class PrimaryCustomizer(HttpMessageHandler primary) : ILlmHttpClientCustomizer
    {
        public HttpMessageHandler? CreatePrimaryHandler(string clientName, IServiceProvider services) => primary;

        public IReadOnlyList<DelegatingHandler> CreateHandlers(string clientName, IServiceProvider services) => [];

        public bool IsRefusedDestination(Exception exception) => false;
    }
}
