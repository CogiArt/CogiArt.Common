// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Nodes;

namespace CogiArt.Common.Api.Tests.McpClient;

/// <summary>
/// Outermost handler a test adds to the area's named client: a POST whose JSON-RPC method is the pause's method waits at
/// <see cref="McpRequestPause"/> before it is sent; every other request passes unchanged.
/// </summary>
/// <param name="pause">The shared pause (one handler is built per handler pipeline)</param>
internal sealed class McpRequestPauseHandler(McpRequestPause pause) : DelegatingHandler
{
    private const string MethodField = "method";

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (request.Method == HttpMethod.Post && request.Content is not null)
        {
            var body = await request.Content.ReadAsStringAsync(cancellationToken);
            if (JsonNode.Parse(body)?[MethodField]?.GetValue<string>() == pause.Method)
            {
                await pause.HoldAsync(cancellationToken);
            }
        }

        return await base.SendAsync(request, cancellationToken);
    }
}