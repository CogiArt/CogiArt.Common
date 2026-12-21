// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Text;
using System.Text.Json;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Protocol;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Mcp;

/// <summary>
/// What the MCP SDK (ModelContextProtocol.AspNetCore 2.4.0) does on the wire in stateless mode, pinned so an SDK update that changes
/// it fails here first: the route answers POST only (GET and DELETE 405); a client must accept both <c>application/json</c> and
/// <c>text/event-stream</c> (406 otherwise); an answer is one server-sent event <c>message</c>; a stateless server answers
/// <c>tools/list</c> without a prior <c>initialize</c>; a JSON-RPC batch (an array) is refused with 400 before any handler runs, so one
/// POST carries exactly one message and a limit per request is a limit per message; a notification answers 202; and the SDK logs each
/// handled method name (Information) under the category <c>ModelContextProtocol</c> (which the library switches off).
/// </summary>
[TestFixture]
public class McpSdkFactsTests
{
    internal const string BothAcceptTypes = "application/json, text/event-stream";
    private const string Initialize =
        "{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"initialize\",\"params\":{\"protocolVersion\":\"2025-06-18\",\"capabilities\":{},\"clientInfo\":{\"name\":\"t\",\"version\":\"1\"}}}";
    private const string ListTools = "{\"jsonrpc\":\"2.0\",\"id\":2,\"method\":\"tools/list\"}";

    private WebApplication _app = null!;
    private HttpClient _client = null!;
    private LogCapture _logs = null!;
    private int _listCalls;

    [SetUp]
    public async Task SetUp()
    {
        _logs = new LogCapture();
        _listCalls = 0;
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        builder.Logging.SetMinimumLevel(LogLevel.Information);
        builder.Logging.AddProvider(new CapturingLoggerProvider(_logs));
        builder.Services.AddMcpServer().WithHttpTransport(transport => transport.Stateless = true)
            .WithListToolsHandler((_, _) =>
            {
                Interlocked.Increment(ref _listCalls);
                return ValueTask.FromResult(new ListToolsResult
                {
                    Tools = [new Tool { Name = "probe", InputSchema = JsonDocument.Parse("{\"type\":\"object\"}").RootElement }],
                });
            });
        _app = builder.Build();
        _app.MapMcp("/mcp");
        await _app.StartAsync();
        _client = _app.GetTestClient();
    }

    [TearDown]
    public async Task TearDown()
    {
        _client.Dispose();
        await _app.DisposeAsync();
    }

    [Test]
    public async Task Initialize_answers_one_server_sent_event()
    {
        using var response = await PostAsync(Initialize, BothAcceptTypes);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Content.Headers.ContentType!.MediaType.ShouldBe("text/event-stream");
        (await response.Content.ReadAsStringAsync()).ShouldStartWith("event: message");
    }

    [TestCase(null)]
    [TestCase("application/json")]
    public async Task A_client_that_does_not_accept_both_types_gets_406(string? accept)
    {
        using var response = await PostAsync(Initialize, accept);

        response.StatusCode.ShouldBe(HttpStatusCode.NotAcceptable);
    }

    [Test]
    public async Task Tools_are_listed_without_a_prior_initialize()
    {
        using var response = await PostAsync(ListTools, BothAcceptTypes);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync()).ShouldContain("\"probe\"");
    }

    [TestCase(2)]
    [TestCase(1)]
    public async Task A_batch_is_refused_with_400_before_any_handler_runs(int messages)
    {
        var batch = "[" + string.Join(',', Enumerable.Repeat(ListTools, messages)) + "]";

        using var response = await PostAsync(batch, BothAcceptTypes);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        _listCalls.ShouldBe(0);
    }

    [TestCase("GET")]
    [TestCase("DELETE")]
    public async Task Only_post_is_mapped(string method)
    {
        using var request = new HttpRequestMessage(new HttpMethod(method), "/mcp");
        request.Headers.TryAddWithoutValidation("Accept", BothAcceptTypes);

        using var response = await _client.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.MethodNotAllowed);
    }

    [Test]
    public async Task A_notification_answers_202()
    {
        using var response = await PostAsync("{\"jsonrpc\":\"2.0\",\"method\":\"notifications/initialized\"}", BothAcceptTypes);

        response.StatusCode.ShouldBe(HttpStatusCode.Accepted);
    }

    [Test]
    public async Task The_sdk_logs_the_method_name_at_information_under_its_own_category()
    {
        using var response = await PostAsync(ListTools, BothAcceptTypes);

        _logs.Entries.ShouldContain(entry =>
            entry.Category.StartsWith("ModelContextProtocol", StringComparison.Ordinal)
            && entry.Message.Contains("tools/list", StringComparison.Ordinal));
    }

    private Task<HttpResponseMessage> PostAsync(string body, string? accept)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/mcp") { Content = new StringContent(body, Encoding.UTF8, "application/json") };
        if (accept is not null)
        {
            request.Headers.TryAddWithoutValidation("Accept", accept);
        }

        return _client.SendAsync(request);
    }
}
