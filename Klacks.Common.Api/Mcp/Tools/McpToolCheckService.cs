// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using ModelContextProtocol.Server;

namespace Klacks.Common.Api.Mcp.Tools;

/// <summary>
/// Stops the host start when a tool breaks <see cref="McpToolRules"/>: it resolves the app's tools in their own scope and reads their
/// descriptors, and reads the SDK's own tool collection. A hosted service, so a headless host is checked too.
/// </summary>
/// <param name="scopes">Creates the scope the tools are resolved in</param>
/// <param name="server">The SDK's server options with its own tool collection</param>
internal sealed class McpToolCheckService(IServiceScopeFactory scopes, IOptions<McpServerOptions> server) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        using var scope = scopes.CreateScope();
        var descriptors = scope.ServiceProvider.GetServices<IKcMcpTool>().Select(tool => tool.Descriptor).ToList();
        if (!McpToolRules.AreValid(descriptors))
        {
            throw new InvalidOperationException(McpToolTexts.InvalidToolsMessage);
        }

        if (!McpToolRules.HaveHints(server.Value.ToolCollection ?? []))
        {
            throw new InvalidOperationException(McpToolTexts.SdkToolWithoutHintsMessage);
        }

        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
