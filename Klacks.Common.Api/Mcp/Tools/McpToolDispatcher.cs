// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Klacks.Common.Api.Mcp.Auth;
using Microsoft.Extensions.Logging;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace Klacks.Common.Api.Mcp.Tools;

/// <summary>
/// Answers the SDK's two tool requests from the app's tools (<see cref="IKcMcpTool"/>). Both need a principal signed in by an MCP token.
/// The list shows each tool with exactly the four hints it states. A call runs the tool with the caller and the arguments; a result is
/// wrapped in <see cref="McpUntrustedFrame"/>, a refusal goes back unframed as an error, and the text is capped
/// (<see cref="McpResultCap"/>). An unknown tool is the protocol error InvalidParams and any failure of a tool InternalError; neither
/// repeats the tool name or the exception text, and the log names the exception type only.
/// </summary>
/// <param name="tools">The app's tools of this request scope</param>
/// <param name="logger">Receives the type of an unexpected exception</param>
public sealed class McpToolDispatcher(IEnumerable<IKcMcpTool> tools, ILogger<McpToolDispatcher> logger)
{
    private const string ToolFailedMessage = "An MCP tool call failed ({ExceptionType})";

    public ValueTask<ListToolsResult> ListToolsAsync(RequestContext<ListToolsRequestParams> request, CancellationToken cancellationToken)
    {
        CallerOf(request);
        return ValueTask.FromResult(new ListToolsResult { Tools = tools.Select(tool => ToTool(tool.Descriptor)).ToList() });
    }

    public async ValueTask<CallToolResult> CallToolAsync(RequestContext<CallToolRequestParams> request, CancellationToken cancellationToken)
    {
        var caller = CallerOf(request);
        var name = request.Params?.Name;
        var tool = tools.FirstOrDefault(candidate => string.Equals(candidate.Descriptor.Name, name, StringComparison.Ordinal))
            ?? throw new McpProtocolException(McpToolTexts.UnknownTool, McpErrorCode.InvalidParams);
        IReadOnlyDictionary<string, JsonElement> arguments = request.Params?.Arguments is { } sent
            ? new Dictionary<string, JsonElement>(sent, StringComparer.Ordinal)
            : new Dictionary<string, JsonElement>();
        McpToolResult result;
        try
        {
            result = await tool.CallAsync(new McpToolCall(caller, arguments), cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogWarning(ToolFailedMessage, exception.GetType().Name);
            throw new McpProtocolException(McpToolTexts.InternalError, McpErrorCode.InternalError);
        }

        var body = result.IsError ? result.Data : McpUntrustedFrame.Wrap(result.Data);
        var text = McpResultCap.Cut(body?.ToJsonString() ?? string.Empty);
        return new CallToolResult { IsError = result.IsError, Content = [new TextContentBlock { Text = text }] };
    }

    private static McpCaller CallerOf<TParams>(RequestContext<TParams> request) =>
        McpCallerReader.Read(request.User) ?? throw new McpProtocolException(McpToolTexts.NotSignedIn, McpErrorCode.InvalidRequest);

    private static Tool ToTool(McpToolDescriptor descriptor) => new()
    {
        Name = descriptor.Name,
        Description = descriptor.Description,
        InputSchema = descriptor.InputSchema,
        Annotations = new ToolAnnotations
        {
            ReadOnlyHint = descriptor.Hints.ReadOnly,
            DestructiveHint = descriptor.Hints.Destructive,
            IdempotentHint = descriptor.Hints.Idempotent,
            OpenWorldHint = descriptor.Hints.OpenWorld,
        },
    };
}
