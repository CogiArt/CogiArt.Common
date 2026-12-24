// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Concurrent;
using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Net.Http.Headers;
using ModelContextProtocol.Protocol;

namespace CogiArt.Common.Api.Tests.McpClient;

/// <summary>
/// A stand-alone MCP server for the McpClient tests, built from the SDK alone: Kestrel on a free loopback port, Streamable HTTP
/// (stateless by default, stateful on request) at <see cref="Route"/>, on a given port when a test restarts it in place (a stop
/// waits at most one second for requests in flight, then cuts their connections), a bearer token it expects (any other answers 401), a tool list and a call handler the test can change at
/// any time, and a record of what reached it (methods, authorization values, cookies, <c>Mcp-Param-*</c> headers, every POST body, the session id each request carried, every answer's status and issued session id).
/// It is its own host on its own port, never an endpoint of the app under test (plan Q14).
/// </summary>
internal sealed class McpPeerHost : IAsyncDisposable
{
    internal const string Route = "/mcp";
    internal const string ReadToolName = "peer_list_items";
    internal const string WriteToolName = "peer_create_item";
    internal const string ServerName = "peer-server";
    internal const string ServerVersion = "1.0.0";
    private const string ToolsCallMethod = "tools/call";
    private const string EventStreamType = "text/event-stream";
    private const string BearerPrefix = "Bearer ";
    private const string ParamHeaderPrefix = "Mcp-Param-";
    private const string SessionHeader = "Mcp-Session-Id";

    private const int RebindAttempts = 50;
    private static readonly TimeSpan ShutdownTimeout = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan RebindDelay = TimeSpan.FromMilliseconds(100);

    private readonly WebApplication _app;
    private int _active;
    private int _maxActive;
    private int _disposed;

    private McpPeerHost(WebApplication app, string token)
    {
        _app = app;
        Token = token;
    }

    internal string Token { get; set; }

    internal string BaseUrl { get; private set; } = string.Empty;

    internal int Port { get; private set; }

    internal List<Tool> Tools { get; set; } = [ReadTool(), WriteTool()];

    internal Func<CallToolRequestParams, CallToolResult> OnCall { get; set; } = request => Text("ok:" + request.Name);

    internal string? SetCookie { get; set; }

    /// <summary>When set, a tools/call request gets 200 with an event-stream header, then nothing more until the client gives up.</summary>
    internal bool StallCalls { get; set; }

    /// <summary>When set, a DELETE (the client ending its session) is held open without an answer.</summary>
    internal bool StallDeletes { get; set; }

    /// <summary>When set, a tools/call request is answered with this status and reaches no SDK server (the tool does not run).</summary>
    internal int? CallStatus { get; set; }

    /// <summary>When set, a DELETE (the client ending its session) is answered with this status and reaches no SDK server.</summary>
    internal int? DeleteStatus { get; set; }

    /// <summary>The status a request with another token gets.</summary>
    internal int RefusalStatus { get; set; } = (int)HttpStatusCode.Unauthorized;

    /// <summary>When set, runs before a request is answered.</summary>
    internal Func<Task>? BeforeAnswer { get; set; }

    /// <summary>The most requests that were in progress at the same time.</summary>
    internal int MaxActiveRequests => Volatile.Read(ref _maxActive);

    internal ConcurrentQueue<string> Methods { get; } = new();

    internal ConcurrentQueue<string> Authorizations { get; } = new();

    internal ConcurrentQueue<string> Cookies { get; } = new();

    internal ConcurrentQueue<string> ParamHeaders { get; } = new();

    internal ConcurrentQueue<string> Bodies { get; } = new();

    internal ConcurrentQueue<JsonObject?> CallArguments { get; } = new();

    /// <summary>Every request as "method" (JSON-RPC method or HTTP verb) with the <c>Mcp-Session-Id</c> it carried (null: none).</summary>
    internal ConcurrentQueue<KeyValuePair<string, string?>> SessionRequests { get; } = new();

    /// <summary>Every answer as "method" with its status code, in the order the answers started.</summary>
    internal ConcurrentQueue<KeyValuePair<string, int>> Answers { get; } = new();

    /// <summary>Every <c>Mcp-Session-Id</c> the server put on an answer.</summary>
    internal ConcurrentQueue<string> IssuedSessions { get; } = new();

    /// <summary>
    /// When set, a request with this JSON-RPC method (or HTTP verb) that carries a session id reaches the SDK server with an id it never
    /// issued, as after a restart or an evicted session: the SDK server answers it as an unknown session.
    /// </summary>
    internal string? ForgetSessionOn { get; set; }

    internal int Requests => Methods.Count;

    internal static async Task<McpPeerHost> StartAsync(
        string token, string serverName = ServerName, string serverVersion = ServerVersion, bool stateless = true, JsonNode? tokenScope = null, int port = 0)
    {
        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseKestrel().UseUrls($"http://127.0.0.1:{port}");
        builder.Services.Configure<HostOptions>(options => options.ShutdownTimeout = ShutdownTimeout);
        McpPeerHost? self = null;
        builder.Services.AddMcpServer(options =>
            {
                options.ServerInfo = new Implementation { Name = serverName, Version = serverVersion };
                if (tokenScope is not null)
                {
                    options.Capabilities = new ServerCapabilities
                    {
                        Experimental = new Dictionary<string, object> { [CogiArt.Common.Api.Mcp.McpTokenScopeCapability.Key] = tokenScope },
                    };
                }
            })
            .WithHttpTransport(transport => transport.Stateless = stateless)
            .WithListToolsHandler((_, _) => ValueTask.FromResult(new ListToolsResult { Tools = self!.Tools }))
            .WithCallToolHandler((request, _) =>
            {
                self!.CallArguments.Enqueue(request.Params?.Arguments is { } arguments
                    ? JsonSerializer.SerializeToNode(arguments) as JsonObject
                    : null);
                return ValueTask.FromResult(self.OnCall(request.Params!));
            });
        var app = builder.Build();
        self = new McpPeerHost(app, token);
        app.Use(async (context, next) => await self.RecordAsync(context, next));
        app.MapMcp(Route);
        await app.StartAsync();
        var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
        self.Port = new Uri(address).Port;
        self.BaseUrl = $"http://127.0.0.1:{self.Port}{Route}";
        return self;
    }

    internal static Tool ReadTool(string description = "Lists the items.") => new()
    {
        Name = ReadToolName,
        Description = description,
        InputSchema = JsonDocument.Parse("{\"type\":\"object\",\"properties\":{\"filter\":{\"type\":\"string\"}}}").RootElement,
        Annotations = new ToolAnnotations { ReadOnlyHint = true, DestructiveHint = false, IdempotentHint = true, OpenWorldHint = false },
    };

    internal static Tool WriteTool() => new()
    {
        Name = WriteToolName,
        Description = "Creates an item.",
        InputSchema = JsonDocument.Parse("{\"type\":\"object\",\"properties\":{\"text\":{\"type\":\"string\"}},\"required\":[\"text\"]}").RootElement,
        Annotations = new ToolAnnotations { ReadOnlyHint = false, DestructiveHint = false, IdempotentHint = false, OpenWorldHint = false },
    };

    internal static CallToolResult Text(string text) => new() { Content = [new TextContentBlock { Text = text }] };

    /// <summary>
    /// Stops this host for real and starts a new stateful one on the same port (same token, a fresh session store); a bind that fails
    /// because the port is not free yet is retried for up to five seconds.
    /// </summary>
    internal async Task<McpPeerHost> RestartAsync()
    {
        await DisposeAsync();
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return await StartAsync(Token, stateless: false, port: Port);
            }
            catch (IOException) when (attempt < RebindAttempts)
            {
                await Task.Delay(RebindDelay);
            }
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 0)
        {
            await _app.DisposeAsync();
        }
    }

    private async Task RecordAsync(HttpContext context, Func<Task> next)
    {
        var authorization = context.Request.Headers.Authorization.ToString();
        Authorizations.Enqueue(authorization);
        if (context.Request.Headers.TryGetValue(HeaderNames.Cookie, out var cookie))
        {
            Cookies.Enqueue(cookie.ToString());
        }

        foreach (var header in context.Request.Headers.Where(pair => pair.Key.StartsWith(ParamHeaderPrefix, StringComparison.OrdinalIgnoreCase)))
        {
            ParamHeaders.Enqueue(header.Key + "=" + header.Value);
        }

        var active = Interlocked.Increment(ref _active);
        InterlockedMax(active);
        try
        {
            await HandleAsync(context, next, authorization);
        }
        finally
        {
            Interlocked.Decrement(ref _active);
        }
    }

    private void InterlockedMax(int value)
    {
        var current = Volatile.Read(ref _maxActive);
        while (value > current)
        {
            var seen = Interlocked.CompareExchange(ref _maxActive, value, current);
            if (seen == current)
            {
                return;
            }

            current = seen;
        }
    }

    private async Task HandleAsync(HttpContext context, Func<Task> next, string authorization)
    {
        var method = await MethodAsync(context.Request);
        Methods.Enqueue(method);
        RecordSession(context, method);
        if (BeforeAnswer is { } before)
        {
            await before();
        }

        if (StallDeletes && HttpMethods.IsDelete(context.Request.Method))
        {
            await Task.Delay(Timeout.Infinite, context.RequestAborted).ContinueWith(_ => { }, TaskScheduler.Default);
            return;
        }

        if (DeleteStatus is { } deleteStatus && HttpMethods.IsDelete(context.Request.Method))
        {
            context.Response.StatusCode = deleteStatus;
            return;
        }

        if (SetCookie is not null)
        {
            context.Response.Headers.Append(HeaderNames.SetCookie, SetCookie);
        }

        if (authorization != BearerPrefix + Token)
        {
            context.Response.StatusCode = RefusalStatus;
            return;
        }

        if (CallStatus is { } callStatus && method == ToolsCallMethod)
        {
            context.Response.StatusCode = callStatus;
            return;
        }

        if (StallCalls && method == ToolsCallMethod)
        {
            context.Response.StatusCode = (int)HttpStatusCode.OK;
            context.Response.ContentType = EventStreamType;
            await context.Response.Body.FlushAsync(context.RequestAborted);
            await Task.Delay(Timeout.Infinite, context.RequestAborted).ContinueWith(_ => { }, TaskScheduler.Default);
            return;
        }

        await next();
    }

    private void RecordSession(HttpContext context, string method)
    {
        var carried = context.Request.Headers.TryGetValue(SessionHeader, out var session) ? session.ToString() : null;
        SessionRequests.Enqueue(new(method, carried));
        if (carried is not null && method == ForgetSessionOn)
        {
            context.Request.Headers[SessionHeader] = Guid.NewGuid().ToString("N");
        }

        context.Response.OnStarting(() =>
        {
            Answers.Enqueue(new(method, context.Response.StatusCode));
            if (context.Response.Headers.TryGetValue(SessionHeader, out var issued))
            {
                IssuedSessions.Enqueue(issued.ToString());
            }

            return Task.CompletedTask;
        });
    }

    private async Task<string> MethodAsync(HttpRequest request)
    {
        if (!HttpMethods.IsPost(request.Method))
        {
            return request.Method;
        }

        request.EnableBuffering();
        using var reader = new StreamReader(request.Body, leaveOpen: true);
        var body = await reader.ReadToEndAsync();
        request.Body.Position = 0;
        Bodies.Enqueue(body);
        return JsonNode.Parse(body)?["method"]?.GetValue<string>() ?? string.Empty;
    }
}
