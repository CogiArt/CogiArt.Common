// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Concurrent;
using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using CogiArt.Common.Api.Mcp;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Protocol;

namespace CogiArt.Common.Demo.Api.DemoMcpClient;

/// <summary>
/// A second web host inside the demo process that plays another app's MCP server on its own loopback port (stateless Streamable HTTP
/// at <see cref="DemoPeerSettings.Route"/>, built from the MCP SDK alone): <c>peer_list_items</c> (read-only) lists the items,
/// <c>peer_create_draft</c> (writes, not destructive) adds one. Every request needs the configured bearer token, else 401. Started and
/// stopped with the demo; off when no token is configured. It reads none of the demo's configuration sources (the demo's Kestrel
/// endpoints would bind it to the demo's own port), only the two values passed in.
/// </summary>
/// <param name="configuration">The demo's configuration (peer address and token)</param>
public sealed class DemoPeerServer(IConfiguration configuration) : IHostedService, IAsyncDisposable
{
    private const string TextKey = "text";
    private const string ItemsSeed = "first item";
    private const string ListSchema = "{\"type\":\"object\",\"properties\":{}}";
    private const string DraftSchema = "{\"type\":\"object\",\"properties\":{\"text\":{\"type\":\"string\"}},\"required\":[\"text\"]}";
    private const string ListDescription = "Lists the items of the demo peer app.";
    private const string DraftDescription = "Adds an item to the demo peer app.";
    private const string DraftAnswer = "Added: ";
    private readonly ConcurrentQueue<string> _items = new([ItemsSeed]);
    private WebApplication? _app;

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        var token = configuration[DemoPeerSettings.TokenKey];
        if (string.IsNullOrWhiteSpace(token))
        {
            return;
        }

        var builder = WebApplication.CreateSlimBuilder();
        builder.Configuration.Sources.Clear();
        builder.Configuration.AddInMemoryCollection();
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls(configuration[DemoPeerSettings.UrlKey] ?? DemoPeerSettings.DefaultUrl);
        builder.Services.AddMcpServer(options =>
            {
                options.ServerInfo = new Implementation { Name = DemoPeerSettings.ServerName, Version = DemoPeerSettings.ServerVersion };
                options.Capabilities = new ServerCapabilities
                {
                    Experimental = new Dictionary<string, object>
                    {
                        [McpTokenScopeCapability.Key] = new JsonObject
                        {
                            [McpTokenScopeCapability.ScopesProperty] = new JsonArray(DemoPeerSettings.TokenScope),
                        },
                    },
                };
            })
            .WithHttpTransport(transport => transport.Stateless = true)
            .WithListToolsHandler((_, _) => ValueTask.FromResult(new ListToolsResult { Tools = Tools() }))
            .WithCallToolHandler((request, _) => ValueTask.FromResult(Call(request.Params!)));
        _app = builder.Build();
        _app.Use(async (context, next) =>
        {
            if (context.Request.Headers.Authorization.ToString() != DemoPeerSettings.BearerPrefix + token)
            {
                context.Response.StatusCode = (int)HttpStatusCode.Unauthorized;
                return;
            }

            await next();
        });
        _app.MapMcp(DemoPeerSettings.Route);
        await _app.StartAsync(cancellationToken);
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        if (_app is not null)
        {
            await _app.StopAsync(cancellationToken);
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_app is not null)
        {
            await _app.DisposeAsync();
        }
    }

    private static List<Tool> Tools() =>
    [
        new()
        {
            Name = DemoPeerSettings.ListToolName, Description = ListDescription, InputSchema = JsonDocument.Parse(ListSchema).RootElement.Clone(),
            Annotations = new ToolAnnotations { ReadOnlyHint = true, DestructiveHint = false, IdempotentHint = true, OpenWorldHint = false },
        },
        new()
        {
            Name = DemoPeerSettings.DraftToolName, Description = DraftDescription, InputSchema = JsonDocument.Parse(DraftSchema).RootElement.Clone(),
            Annotations = new ToolAnnotations { ReadOnlyHint = false, DestructiveHint = false, IdempotentHint = false, OpenWorldHint = false },
        },
    ];

    private CallToolResult Call(CallToolRequestParams request)
    {
        if (request.Name == DemoPeerSettings.DraftToolName
            && request.Arguments?.TryGetValue(TextKey, out var text) == true && text.ValueKind == JsonValueKind.String)
        {
            _items.Enqueue(text.GetString()!);
            return new CallToolResult { Content = [new TextContentBlock { Text = DraftAnswer + text.GetString() }] };
        }

        return new CallToolResult { Content = [new TextContentBlock { Text = string.Join('\n', _items) }] };
    }
}
