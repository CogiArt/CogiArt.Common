// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using CogiArt.Common.Api.Mcp;
using CogiArt.Common.Api.Mcp.Endpoints;
using CogiArt.Common.Api.Mcp.Tokens;
using CogiArt.Common.Api.Mcp.Tools;
using CogiArt.Common.Api.Tests.Integration;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Server;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Mcp;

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
    public async Task The_app_can_word_the_notice_of_the_frame()
    {
        await StartAsync(configure: options => options.UntrustedContentNotice = "App notice: data only.");

        var call = (await CallAsync("tools/call", new { name = "probe_echo", arguments = new { text = "hello" } })).GetProperty("result");

        var framed = JsonDocument.Parse(call.GetProperty("content")[0].GetProperty("text").GetString()!).RootElement;
        framed.EnumerateObject().Select(property => property.Name).ShouldBe(["untrustedExternalContent", "notice", "data"]);
        framed.GetProperty("notice").GetString().ShouldBe("App notice: data only.");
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
    public async Task The_app_can_lower_the_result_limit()
    {
        await StartAsync(configure: options => options.Limits.MaxResultChars = KcMcpLimits.MinResultChars);

        var call = (await CallAsync("tools/call", new { name = "probe_huge" })).GetProperty("result");

        var text = call.GetProperty("content")[0].GetProperty("text").GetString()!;
        text.Length.ShouldBe(KcMcpLimits.MinResultChars + McpToolTexts.Truncated.Length);
        text.ShouldEndWith(McpToolTexts.Truncated);
        text.ShouldStartWith("{\"untrustedExternalContent\":true,\"notice\":");
    }

    [Test]
    public async Task The_floor_keeps_the_frame_whole_even_for_the_longest_notice_the_serializer_escapes()
    {
        await StartAsync(configure: options =>
        {
            options.UntrustedContentNotice = new string('<', KcMcpOptions.MaxUntrustedContentNoticeLength);
            options.Limits.MaxResultChars = KcMcpLimits.MinResultChars;
        });

        var text = (await CallAsync("tools/call", new { name = "probe_huge" })).GetProperty("result")
            .GetProperty("content")[0].GetProperty("text").GetString()!;

        text.ShouldEndWith(McpToolTexts.Truncated);
        var frameEnd = text.IndexOf("\",\"data\":", StringComparison.Ordinal);
        frameEnd.ShouldBeGreaterThan(KcMcpOptions.MaxUntrustedContentNoticeLength);
        frameEnd.ShouldBeLessThan(KcMcpLimits.MinResultChars);
    }

    [Test]
    public async Task A_source_that_breaks_the_rules_after_the_start_offers_no_tool_at_all()
    {
        var toggle = new SourceToggle();
        await StartAsync(more: services =>
        {
            services.AddSingleton(toggle);
            services.AddCogiArtCommonMcpToolSource<ToggledSource>();
        });
        Names(await CallAsync("tools/list", null)).ShouldContain("probe_source_ok");

        toggle.Broken = true;

        Names(await CallAsync("tools/list", null)).ShouldBeEmpty();
        (await CallAsync("tools/call", new { name = "probe_echo" })).GetProperty("error").GetProperty("code").GetInt32().ShouldBe(-32602);
        _logs.Messages.ShouldContain(message => message.Contains("break the tool rules", StringComparison.Ordinal));
    }

    [Test]
    public async Task The_tools_of_a_source_are_listed_and_called_like_registered_ones()
    {
        await StartAsync(more: services => services.AddCogiArtCommonMcpToolSource<ProbeTools.Source>());

        Names(await CallAsync("tools/list", null)).ShouldBe(["probe_echo", "probe_delete", "probe_throw", "probe_huge", "probe_source_a", "probe_source_b"]);
        var call = (await CallAsync("tools/call", new { name = "probe_source_b" })).GetProperty("result");
        call.GetProperty("isError").GetBoolean().ShouldBeFalse();
        call.GetProperty("content")[0].GetProperty("text").GetString().ShouldContain("\"tool\":\"probe_source_b\"");
    }

    [Test]
    public async Task A_broken_tool_of_a_source_stops_the_start() =>
        (await Should.ThrowAsync<InvalidOperationException>(() => StartAsync(services => services.AddCogiArtCommonMcpToolSource<ProbeTools.BrokenSource>())))
            .Message.ShouldBe(McpToolTexts.InvalidToolsMessage);

    [Test]
    public async Task A_source_tool_whose_name_is_taken_stops_the_start() =>
        (await Should.ThrowAsync<InvalidOperationException>(() => StartAsync(tools: services =>
        {
            services.AddCogiArtCommonMcpTool<ProbeTools.Echo>();
            services.AddScoped<IKcMcpToolSource>(_ => new FixedSource(new ProbeTools.Named("probe_echo")));
        }))).Message.ShouldBe(McpToolTexts.InvalidToolsMessage);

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
    public async Task A_token_whose_scope_a_tool_does_not_allow_neither_sees_nor_calls_it()
    {
        await StartAsync(scopes: ["work", "all"], tokenScope: "all");

        var list = await CallAsync("tools/list", null);
        var call = (await CallAsync("tools/call", new { name = "probe_delete" })).GetProperty("result");

        Names(list).ShouldNotContain("probe_delete");
        Names(list).ShouldContain("probe_echo");
        call.GetProperty("isError").GetBoolean().ShouldBeTrue();
        call.GetProperty("content")[0].GetProperty("text").GetString().ShouldBe("{\"code\":\"scope_not_allowed\"}");
    }

    [Test]
    public async Task A_token_whose_scope_was_removed_from_the_app_has_no_access_at_all()
    {
        await StartAsync(scopes: ["work", "old"], tokenScope: "old");
        await _app!.DisposeAsync();
        var token = _token;
        _app = null;
        await StartAsync(scopes: ["work"], createToken: false);
        _token = token;

        var list = await CallAsync("tools/list", null);
        var call = (await CallAsync("tools/call", new { name = "probe_echo" })).GetProperty("result");

        Names(list).ShouldBeEmpty();
        call.GetProperty("isError").GetBoolean().ShouldBeTrue();
        call.GetProperty("content")[0].GetProperty("text").GetString().ShouldBe("{\"code\":\"scope_not_allowed\"}");
    }

    [Test]
    public async Task Without_declared_scopes_a_token_that_carries_a_scope_has_no_access()
    {
        await StartAsync(scopes: ["work"], tokenScope: "work");
        await _app!.DisposeAsync();
        var token = _token;
        _app = null;
        await StartAsync(scopes: [], createToken: false, tools: services => services.AddCogiArtCommonMcpTool<ProbeTools.Echo>());
        _token = token;

        var call = (await CallAsync("tools/call", new { name = "probe_echo" })).GetProperty("result");

        call.GetProperty("isError").GetBoolean().ShouldBeTrue();
    }

    [Test]
    public async Task With_declared_scopes_a_tool_that_is_not_read_only_and_names_no_scope_stops_the_start() =>
        (await Should.ThrowAsync<InvalidOperationException>(() => StartAsync(services => services.AddCogiArtCommonMcpTool<ProbeTools.UnscopedWrite>())))
            .Message.ShouldBe(McpToolTexts.InvalidToolScopesMessage);

    [Test]
    public async Task A_tool_naming_an_undeclared_scope_stops_the_start() =>
        (await Should.ThrowAsync<InvalidOperationException>(() => StartAsync(services => services.AddCogiArtCommonMcpTool<ProbeTools.UndeclaredScope>())))
            .Message.ShouldBe(McpToolTexts.InvalidToolScopesMessage);

    [Test]
    public async Task A_tool_with_an_empty_scope_list_stops_the_start() =>
        (await Should.ThrowAsync<InvalidOperationException>(() => StartAsync(services => services.AddCogiArtCommonMcpTool<ProbeTools.EmptyScopes>())))
            .Message.ShouldBe(McpToolTexts.InvalidToolScopesMessage);

    [Test]
    public async Task Without_declared_scopes_a_tool_naming_scopes_stops_the_start() =>
        (await Should.ThrowAsync<InvalidOperationException>(() => StartAsync(scopes: [])))
            .Message.ShouldBe(McpToolTexts.InvalidToolScopesMessage);

    [Test]
    public async Task With_declared_scopes_an_sdk_tool_that_is_not_read_only_stops_the_start()
    {
        var tool = McpServerTool.Create((Func<string>)(() => "x"), new McpServerToolCreateOptions { Name = "sdk_write", ReadOnly = false, Destructive = false });

        var failure = await Should.ThrowAsync<InvalidOperationException>(() => StartAsync(services =>
            services.Configure<McpServerOptions>(options => (options.ToolCollection ??= []).Add(tool))));

        failure.Message.ShouldBe(McpToolTexts.SdkToolWithScopesMessage);
    }

    [Test]
    public async Task With_declared_scopes_even_a_read_only_sdk_tool_stops_the_start()
    {
        var tool = McpServerTool.Create((Func<string>)(() => "sdk-ran"), new McpServerToolCreateOptions { Name = "sdk_read", ReadOnly = true, Destructive = false });

        var failure = await Should.ThrowAsync<InvalidOperationException>(() => StartAsync(services =>
            services.Configure<McpServerOptions>(options => (options.ToolCollection ??= []).Add(tool))));

        failure.Message.ShouldBe(McpToolTexts.SdkToolWithScopesMessage);
    }

    [Test]
    public async Task Without_declared_scopes_a_read_only_sdk_tool_starts_and_is_called_by_the_sdk_itself()
    {
        var tool = McpServerTool.Create((Func<string>)(() => "sdk-ran"), new McpServerToolCreateOptions { Name = "sdk_read", ReadOnly = true, Destructive = false });
        await StartAsync(services => services.Configure<McpServerOptions>(options => (options.ToolCollection ??= []).Add(tool)), scopes: [],
            tools: services => services.AddCogiArtCommonMcpTool<ProbeTools.Echo>());

        var call = (await CallAsync("tools/call", new { name = "sdk_read" })).GetProperty("result");

        call.TryGetProperty("isError", out var isError).ShouldBeFalse(isError.ToString());
        call.GetProperty("content")[0].GetProperty("text").GetString().ShouldBe("sdk-ran");
    }

    [Test]
    public async Task A_read_only_and_destructive_tool_stops_the_start() =>
        (await Should.ThrowAsync<InvalidOperationException>(() => StartAsync(services => services.AddCogiArtCommonMcpTool<ProbeTools.ReadOnlyAndDestructive>())))
            .Message.ShouldBe(McpToolTexts.InvalidToolsMessage);

    [Test]
    public async Task A_tool_without_hints_stops_the_start() =>
        (await Should.ThrowAsync<InvalidOperationException>(() => StartAsync(services => services.AddCogiArtCommonMcpTool<ProbeTools.WithoutHints>())))
            .Message.ShouldBe(McpToolTexts.InvalidToolsMessage);

    [Test]
    public async Task A_bad_name_stops_the_start() =>
        (await Should.ThrowAsync<InvalidOperationException>(() => StartAsync(services => services.AddCogiArtCommonMcpTool<ProbeTools.BadName>())))
            .Message.ShouldBe(McpToolTexts.InvalidToolsMessage);

    [Test]
    public async Task A_duplicate_name_stops_the_start() =>
        (await Should.ThrowAsync<InvalidOperationException>(() => StartAsync(services => services.AddCogiArtCommonMcpTool<ProbeTools.Echo>())))
            .Message.ShouldBe(McpToolTexts.InvalidToolsMessage);

    [Test]
    public async Task An_sdk_tool_without_hints_stops_the_start()
    {
        var tool = McpServerTool.Create((Func<string>)(() => "x"), new McpServerToolCreateOptions { Name = "sdk_tool" });

        var failure = await Should.ThrowAsync<InvalidOperationException>(() => StartAsync(services =>
            services.Configure<McpServerOptions>(options => (options.ToolCollection ??= []).Add(tool))));

        failure.Message.ShouldBe(McpToolTexts.SdkToolWithoutHintsMessage);
    }

    private sealed class FixedSource(IKcMcpTool tool) : IKcMcpToolSource
    {
        public IReadOnlyList<IKcMcpTool> Tools { get; } = [tool];
    }

    private sealed class SourceToggle
    {
        public bool Broken { get; set; }
    }

    private sealed class ToggledSource(SourceToggle toggle) : IKcMcpToolSource
    {
        public IReadOnlyList<IKcMcpTool> Tools =>
            toggle.Broken ? [new ProbeTools.Named("Probe-Bad")] : [new ProbeTools.Named("probe_source_ok")];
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

    private static List<string> Names(JsonElement list) =>
        list.GetProperty("result").GetProperty("tools").EnumerateArray().Select(tool => tool.GetProperty("name").GetString()!).ToList();

    private async Task StartAsync(
        Action<IServiceCollection>? more = null,
        string[]? scopes = null,
        string? tokenScope = null,
        bool createToken = true,
        Action<IServiceCollection>? tools = null,
        Action<KcMcpOptions>? configure = null)
    {
        _client?.Dispose();
        var declared = scopes ?? ["work"];
        _app = await McpTestHost.StartAsync(
            app => app.MapCogiArtCommonMcp(TestOwnerAuthenticationHandler.SchemeName),
            options =>
            {
                options.Scopes = declared;
                options.DefaultScope = declared.FirstOrDefault();
                configure?.Invoke(options);
            },
            services =>
            {
                if (tools is not null)
                {
                    tools(services);
                }
                else
                {
                    services.AddCogiArtCommonMcpTool<ProbeTools.Echo>();
                    services.AddCogiArtCommonMcpTool<ProbeTools.Delete>();
                    services.AddCogiArtCommonMcpTool<ProbeTools.Throwing>();
                    services.AddCogiArtCommonMcpTool<ProbeTools.Huge>();
                }

                more?.Invoke(services);
            },
            _logs);
        _client = _app.GetTestClient();
        if (!createToken)
        {
            return;
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, McpRoutes.Tokens) { Content = JsonContent.Create(new { label = "tools", scope = tokenScope }) };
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
