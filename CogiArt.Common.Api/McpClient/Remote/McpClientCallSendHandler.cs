// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.McpClient.Remote;

/// <summary>
/// The innermost handler of the area's named client: while a tool call's <see cref="McpClientCallSendState"/> is armed for the current
/// operation (<see cref="Current"/>, set by <see cref="RemoteMcpServerClient"/>), the first POST is that call; its body is wrapped so the
/// state learns when it began to go out, and the status of the answer is kept. Every other request passes unchanged.
/// </summary>
internal sealed class McpClientCallSendHandler : DelegatingHandler
{
    /// <summary>The send state of the operation running in this flow, or null outside a tool call.</summary>
    internal static readonly AsyncLocal<McpClientCallSendState?> Current = new();

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (Current.Value is not { } state || request.Method != HttpMethod.Post || request.Content is not { } content || !state.Claim())
        {
            return await base.SendAsync(request, cancellationToken);
        }

        request.Content = new McpClientSendMarkingContent(content, state);
        var response = await base.SendAsync(request, cancellationToken);
        state.Answered((int)response.StatusCode);
        return response;
    }
}