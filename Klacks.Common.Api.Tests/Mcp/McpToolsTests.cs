// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Klacks.Common.Api.Mcp;
using Klacks.Common.Api.Mcp.Endpoints;
using Klacks.Common.Api.Mcp.Tokens;
using Klacks.Common.Api.Mcp.Tools;
using Klacks.Common.Api.Tests.Integration;
using Klacks.Common.Api.Tests.Testing;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Server;
using Shouldly;

namespace Klacks.Common.Api.Tests.Mcp;

/// <summary>
/// The tool plumbing: tools are listed with exactly the hints they state; a call reaches the tool with the caller and the arguments; a
/// result comes back in the untrusted frame, a refusal unframed as an error, a huge result cut with a notice; an unknown tool and a
/// failing tool are protocol errors that repeat neither the name nor the exception text (the log names the exception type only). The
/// start is refused for read-only plus destructive, missing hints, bad or duplicate names and SDK tools without hints.
/// </summary>
[TestFixture]
[NonParallelizable]
public class McpToolsTests
{
    private WebApplication? _app;
    private HttpClient _client = null!;
    private LogCapture _logs = null!;
    private string _token = string.Empty;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _logs = new LogCapture();
    }

    [TearDown]
    public async Task TearDown()
    {
        _client?.Dispose();
        if (_app is not null)
        {
            await _app.DisposeAsync();
        }
    }

    [Test]
    public async Task Tools_are_listed_with_exactly_their_hints()
    {
        await StartAsync();

        var result = await CallAsync("tools/list", null);

        var tools = result.GetProperty("result").GetProperty("tools").EnumerateArray().ToDictionary(tool => tool.GetProperty("name").GetString()!);
        tools.Keys.ShouldBe(["probe_echo", "probe_delete", "probe_throw", "probe_huge"], ignoreOrder: true);
        Hints(tools["probe_echo"]).ShouldBe((true, false, true, false));
        Hints(tools["probe_delete"]).ShouldBe((false, true, false, true));
        tools["probe_echo"].GetProperty("description").GetString().ShouldBe("Echoes the caller.");
    }

    [Test]
    public async Task A_call_reaches_the_tool_with_caller_and_arguments_and_comes_back_framed()
    {
        await StartAsync();

        var result = await CallAsync("tools/call", new { name = "probe_echo", arguments = new { text = "hello" } });

        var call = result.GetProperty("result");
        call.GetProperty("isError").GetBoolean().ShouldBeFalse();
        var framed = JsonDocument.Parse(call.GetProperty("content")[0].GetProperty("text").GetString()!).RootElement;
        framed.EnumerateObject().Select(property => property.Name).ShouldBe(["untrustedExternalContent", "notice", "data"]);
        framed.GetProperty("untrustedExternalContent").GetBoolean().ShouldBeTrue();
        framed.GetProperty("data").GetProperty("owner").GetInt32().ShouldBe(7);
        framed.GetProperty("data").GetProperty("scope").GetString().ShouldBe("work");
        framed.GetProperty("data").GetProperty("text").GetString().ShouldBe("hello");
    }

    [Test]
    public async Task A_refusal_is_an_unframed_error()
    {
        await StartAsync();

        var call = (await CallAsync("tools/call", new { name = "probe_delete" })).GetProperty("result");

        call.GetProperty("isError").GetBoolean().ShouldBeTrue();
        call.GetProperty("content")[0].GetProperty("text").GetString().ShouldBe("{\"code\":\"not_found\"}");
    }

    [Test]
    public async Task A_huge_result_is_cut_with_a_notice()
    {
        await StartAsync();

        var call = (await CallAsync("tools/call", new { name = "probe_huge" })).GetProperty("result");

        var text = call.GetProperty("content")[0].GetProperty("text").GetString()!;
        text.Length.ShouldBe(McpResultCap.MaxResultChars + McpToolTexts.Truncated.Length);
        text.ShouldEndWith(McpToolTexts.Truncated);
    }

    [Test]
    public async Task An_unknown_tool_is_a_protocol_error_without_its_name()
    {
        await StartAsync();

        var result = await CallAsync("tools/call", new { name = "probe_secret_name" });

        var error = result.GetProperty("error");
        error.GetProperty("code").GetInt32().ShouldBe(-32602);
        error.GetRawText().ShouldNotContain("probe_secret_name");
    }

    [Test]
    public async Task A_failing_tool_is_an_internal_error_and_the_log_names_only_the_exception_type()
    {
        await StartAsync();

        var result = await CallAsync("tools/call", new { name = "probe_throw" });

        result.GetProperty("error").GetProperty("code").GetInt32().ShouldBe(-32603);
        result.GetRawText().ShouldNotContain(ProbeTools.SecretExceptionText);
        _logs.AllText.ShouldNotContain(text => text.Contains(ProbeTools.SecretExceptionText, StringComparison.Ordinal));
        _logs.Messages.ShouldContain(message => message.Contains(nameof(InvalidOperationException), StringComparison.Ordinal));
    }

    [Test]
    public async Task A_read_only_and_destructive_tool_stops_the_start() =>
        (await Should.ThrowAsync<InvalidOperationException>(() => StartAsync(services => services.AddKlacksCommonMcpTool<ProbeTools.ReadOnlyAndDestructive>())))
            .Message.ShouldBe(McpToolTexts.InvalidToolsMessage);

    [Test]
    public async Task A_tool_without_hints_stops_the_start() =>
        (await Should.ThrowAsync<InvalidOperationException>(() => StartAsync(services => services.AddKlacksCommonMcpTool<ProbeTools.WithoutHints>())))
            .Message.ShouldBe(McpToolTexts.InvalidToolsMessage);

    [Test]
    public async Task A_bad_name_stops_the_start() =>
        (await Should.ThrowAsync<InvalidOperationException>(() => StartAsync(services => services.AddKlacksCommonMcpTool<ProbeTools.BadName>())))
            .Message.ShouldBe(McpToolTexts.InvalidToolsMessage);

    [Test]
    public async Task A_duplicate_name_stops_the_start() =>
        (await Should.ThrowAsync<InvalidOperationException>(() => StartAsync(services => services.AddKlacksCommonMcpTool<ProbeTools.Echo>())))
            .Message.ShouldBe(McpToolTexts.InvalidToolsMessage);

    [Test]
    public async Task An_sdk_tool_without_hints_stops_the_start()
    {
        var tool = McpServerTool.Create((Func<string>)(() => "x"), new McpServerToolCreateOptions { Name = "sdk_tool" });

        var failure = await Should.ThrowAsync<InvalidOperationException>(() => StartAsync(services =>
            services.Configure<McpServerOptions>(options => (options.ToolCollection ??= []).Add(tool))));

        failure.Message.ShouldBe(McpToolTexts.SdkToolWithoutHintsMessage);
    }

    private static (bool, bool, bool, bool) Hints(JsonElement tool)
    {
        var annotations = tool.GetProperty("annotations");
        return (
            annotations.GetProperty("readOnlyHint").GetBoolean(),
            annotations.GetProperty("destructiveHint").GetBoolean(),
            annotations.GetProperty("idempotentHint").GetBoolean(),
            annotations.GetProperty("openWorldHint").GetBoolean());
    }

    private async Task StartAsync(Action<IServiceCollection>? more = null)
    {
        _app = await McpTestHost.StartAsync(
            app => app.MapKlacksCommonMcp(TestOwnerAuthenticationHandler.SchemeName),
            options =>
            {
                options.Scopes = ["work"];
                options.DefaultScope = "work";
            },
            services =>
            {
                services.AddKlacksCommonMcpTool<ProbeTools.Echo>();
                services.AddKlacksCommonMcpTool<ProbeTools.Delete>();
                services.AddKlacksCommonMcpTool<ProbeTools.Throwing>();
                services.AddKlacksCommonMcpTool<ProbeTools.Huge>();
                more?.Invoke(services);
            },
            _logs);
        _client = _app.GetTestClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, McpRoutes.Tokens) { Content = JsonContent.Create(new { label = "tools" }) };
        request.Headers.TryAddWithoutValidation(TestOwnerAuthenticationHandler.Header, "7");
        using var created = await _client.SendAsync(request);
        _token = (await created.Content.ReadFromJsonAsync<McpTokenCreated>())!.Token;
    }

    private async Task<JsonElement> CallAsync(string method, object? parameters)
    {
        var body = JsonSerializer.Serialize(new { jsonrpc = "2.0", id = 1, method, @params = parameters });
        using var request = new HttpRequestMessage(HttpMethod.Post, "/mcp") { Content = new StringContent(body, Encoding.UTF8, "application/json") };
        request.Headers.TryAddWithoutValidation("Accept", McpSdkFactsTests.BothAcceptTypes);
        request.Headers.TryAddWithoutValidation("Authorization", $"Bearer {_token}");
        using var response = await _client.SendAsync(request);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var data = (await response.Content.ReadAsStringAsync()).Split('\n').Single(line => line.StartsWith("data: ", StringComparison.Ordinal));
        return JsonDocument.Parse(data["data: ".Length..]).RootElement.Clone();
    }
}
