// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Sockets;
using System.Text;
using CogiArt.Common.Api.Llm.Clients;
using CogiArt.Common.Api.Llm.Discovery;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Llm;

/// <summary>
/// The probe of a catalogue endpoint (ported from the app's probe tests): one GET of "models" without any key, classified by its
/// status; no answer is unreachable. The library refuses no destination: a probe to an address on this machine or in the LAN is sent.
/// </summary>
[TestFixture]
public class ConnectivityProbeLlmProviderClientTests
{
    private const string BaseUrl = "https://api.groq.com/openai/v1/";

    [TestCase(HttpStatusCode.OK, ProviderConnectivity.Reachable)]
    [TestCase(HttpStatusCode.Unauthorized, ProviderConnectivity.ReachableNeedsKey)]
    [TestCase(HttpStatusCode.Forbidden, ProviderConnectivity.ReachableNeedsKey)]
    [TestCase(HttpStatusCode.NotFound, ProviderConnectivity.Unknown)]
    [TestCase(HttpStatusCode.Found, ProviderConnectivity.Unknown)]
    [TestCase(HttpStatusCode.InternalServerError, ProviderConnectivity.Unknown)]
    public async Task The_status_of_the_models_endpoint_decides(HttpStatusCode status, ProviderConnectivity expected)
    {
        var handler = new FuncHttpMessageHandler((_, _) => Task.FromResult(new HttpResponseMessage(status)));

        var result = await ProbeWith(handler).ProbeAsync(BaseUrl, CancellationToken.None);

        result.ShouldBe(expected);
        var request = handler.Requests.Single();
        request.Method.ShouldBe(HttpMethod.Get);
        request.RequestUri.ShouldBe(new Uri(BaseUrl + "models"));
        request.Headers.Authorization.ShouldBeNull();
        request.Headers.Select(header => header.Key).ShouldNotContain("x-api-key");
        request.Headers.Select(header => header.Key).ShouldNotContain("x-goog-api-key");
    }

    [Test]
    public async Task A_network_failure_or_a_destination_the_app_refuses_is_unreachable()
    {
        var failing = new FuncHttpMessageHandler((_, _) => throw new HttpRequestException("refused"));
        var refused = new FuncHttpMessageHandler((_, _) =>
            throw new HttpRequestException("blocked", new InvalidOperationException("not approved")));

        (await ProbeWith(failing).ProbeAsync(BaseUrl, CancellationToken.None)).ShouldBe(ProviderConnectivity.Unreachable);
        (await ProbeWith(refused).ProbeAsync(BaseUrl, CancellationToken.None)).ShouldBe(ProviderConnectivity.Unreachable);
    }

    [Test]
    public async Task An_endpoint_that_does_not_answer_within_five_seconds_is_unreachable()
    {
        var hanging = new FuncHttpMessageHandler(async (_, token) =>
        {
            await Task.Delay(Timeout.Infinite, token);
            return new HttpResponseMessage(HttpStatusCode.OK);
        });
        var started = DateTime.UtcNow;

        var result = await ProbeWith(hanging).ProbeAsync(BaseUrl, CancellationToken.None);

        result.ShouldBe(ProviderConnectivity.Unreachable);
        (DateTime.UtcNow - started).ShouldBeLessThan(TimeSpan.FromSeconds(10));
    }

    [TestCase("/relative/v1/")]
    [TestCase("//models.example.com/v1/")]
    [TestCase("file:///srv/models/")]
    [TestCase("ftp://models.example.com/v1/")]
    public async Task A_url_that_is_no_absolute_web_address_is_unreachable_without_a_request(string baseUrl)
    {
        var handler = new FuncHttpMessageHandler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)));

        (await ProbeWith(handler).ProbeAsync(baseUrl, CancellationToken.None)).ShouldBe(ProviderConnectivity.Unreachable);
        handler.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task A_probe_to_a_lan_catalogue_address_is_not_refused_by_the_library()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        try
        {
            var answered = AnswerOnceAsync(listener, "HTTP/1.1 401 Unauthorized\r\nContent-Length: 0\r\nConnection: close\r\n\r\n");
            await using var services = new ServiceCollection().AddLogging().AddCogiArtCommonLlmHttpClients().BuildServiceProvider();
            var probe = new ConnectivityProbeLlmProviderClient(
                services.GetRequiredService<IHttpClientFactory>(), NullLogger<ConnectivityProbeLlmProviderClient>.Instance);

            var result = await probe.ProbeAsync($"http://127.0.0.1:{((IPEndPoint)listener.LocalEndpoint).Port}/v1/", CancellationToken.None);

            result.ShouldBe(ProviderConnectivity.ReachableNeedsKey);
            (await answered).ShouldStartWith("GET /v1/models ");
        }
        finally
        {
            listener.Stop();
        }
    }

    private static async Task<string> AnswerOnceAsync(TcpListener listener, string response)
    {
        using var client = await listener.AcceptTcpClientAsync();
        var stream = client.GetStream();
        var buffer = new byte[4096];
        var read = await stream.ReadAsync(buffer);
        await stream.WriteAsync(Encoding.ASCII.GetBytes(response));
        return Encoding.ASCII.GetString(buffer, 0, read);
    }

    private static ConnectivityProbeLlmProviderClient ProbeWith(HttpMessageHandler handler)
    {
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(LlmHttpClientNames.Discovery).Returns(_ => new HttpClient(handler, disposeHandler: false));
        return new ConnectivityProbeLlmProviderClient(factory, NullLogger<ConnectivityProbeLlmProviderClient>.Instance);
    }
}
