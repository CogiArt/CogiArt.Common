// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Mcp.Auth;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace CogiArt.Common.Api.Mcp.Tools;

/// <summary>
/// Answers the SDK's two tool requests from the app's tools (<see cref="IKcMcpTool"/>). Both need a principal signed in by an MCP token.
/// The list shows each tool the token's scope may use (<see cref="McpToolRules.MayUse"/>) with exactly the four hints it states; a call
/// of a tool the scope may not use is refused with the code <see cref="McpToolTexts.ScopeNotAllowedCode"/> before the tool runs. A call runs the tool with the caller and the arguments; a result is
/// wrapped in <see cref="McpUntrustedFrame"/>, a refusal goes back unframed as an error, and the text is capped
/// (<see cref="McpResultCap"/>, at <see cref="KcMcpLimits.MaxResultChars"/>). An unknown tool is the protocol error InvalidParams and any failure of a tool InternalError; neither
/// repeats the tool name or the exception text, and the log names the exception type only.
/// </summary>
/// <param name="registered">The app's tools of this request scope, registered one by one</param>
/// <param name="logger">Receives the type of an unexpected exception, and a warning when the tools of a source break the tool rules</param>
/// <param name="options">The declared scopes and the result limit</param>
/// <param name="sources">The app's tool sources of this request scope (<see cref="IKcMcpToolSource"/>); their tools are checked against
/// <see cref="McpToolRules"/> on every request, and when the set breaks them no tool is offered (fail-closed)</param>
public sealed class McpToolDispatcher(
    IEnumerable<IKcMcpTool> registered,
    ILogger<McpToolDispatcher> logger,
    IOptions<CogiArtCommonOptions> options,
    IEnumerable<IKcMcpToolSource>? sources = null)
{
    private const string ToolFailedMessage = "An MCP tool call failed ({ExceptionType})";
    private const string SourceToolsInvalidMessage = "The MCP tools of a tool source break the tool rules; no tool is offered";

    private readonly IReadOnlyList<IKcMcpTool> _tools = Checked(registered, sources?.ToList() ?? [], options.Value.Mcp.Scopes, logger);

    public ValueTask<ListToolsResult> ListToolsAsync(RequestContext<ListToolsRequestParams> request, CancellationToken cancellationToken)
    {
        var caller = CallerOf(request);
        var scopes = options.Value.Mcp.Scopes;
        return ValueTask.FromResult(new ListToolsResult
        {
            Tools = _tools.Where(tool => McpToolRules.MayUse(tool.Descriptor, caller.Scope, scopes)).Select(tool => ToTool(tool.Descriptor)).ToList(),
        });
    }

    public async ValueTask<CallToolResult> CallToolAsync(RequestContext<CallToolRequestParams> request, CancellationToken cancellationToken)
    {
        var caller = CallerOf(request);
        var name = request.Params?.Name;
        var tool = _tools.FirstOrDefault(candidate => string.Equals(candidate.Descriptor.Name, name, StringComparison.Ordinal))
            ?? throw new McpProtocolException(McpToolTexts.UnknownTool, McpErrorCode.InvalidParams);
        if (!McpToolRules.MayUse(tool.Descriptor, caller.Scope, options.Value.Mcp.Scopes))
        {
            return Answer(McpToolResult.Refused(McpToolTexts.ScopeNotAllowedCode));
        }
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

        return Answer(result);
    }

    private CallToolResult Answer(McpToolResult result)
    {
        var body = result.IsError ? result.Data : McpUntrustedFrame.Wrap(result.Data, options.Value.Mcp.UntrustedContentNotice);
        var text = McpResultCap.Cut(body?.ToJsonString() ?? string.Empty, options.Value.Mcp.Limits.MaxResultChars);
        return new CallToolResult { IsError = result.IsError, Content = [new TextContentBlock { Text = text }] };
    }

    private static IReadOnlyList<IKcMcpTool> Checked(
        IEnumerable<IKcMcpTool> registered, IReadOnlyList<IKcMcpToolSource> sources, IReadOnlyList<string> scopes, ILogger logger)
    {
        if (sources.Count == 0)
        {
            return McpToolSet.Of(registered, sources);
        }

        try
        {
            var tools = McpToolSet.Of(registered, sources);
            var descriptors = tools.Select(tool => tool.Descriptor).ToList();
            if (McpToolRules.AreValid(descriptors) && McpToolRules.HaveValidScopes(descriptors, scopes))
            {
                return tools;
            }
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
        }

        logger.LogWarning(SourceToolsInvalidMessage);
        return [];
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
