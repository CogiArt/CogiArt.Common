// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using ModelContextProtocol.Server;

namespace CogiArt.Common.Api.Mcp.Tools;

/// <summary>
/// Stops the host start when a tool breaks <see cref="McpToolRules"/> (including the scope rules against the declared scopes): it resolves the app's tools (also those of its tool sources) in their own scope and reads their
/// descriptors, and reads the SDK's own tool collection. A hosted service, so a headless host is checked too.
/// </summary>
/// <param name="scopes">Creates the scope the tools are resolved in</param>
/// <param name="server">The SDK's server options with its own tool collection</param>
/// <param name="options">The declared scopes</param>
internal sealed class McpToolCheckService(IServiceScopeFactory scopes, IOptions<McpServerOptions> server, IOptions<CogiArtCommonOptions> options)
    : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        using var scope = scopes.CreateScope();
        var descriptors = McpToolSet.Of(scope.ServiceProvider).Select(tool => tool.Descriptor).ToList();
        if (!McpToolRules.AreValid(descriptors))
        {
            throw new InvalidOperationException(McpToolTexts.InvalidToolsMessage);
        }

        var declared = options.Value.Mcp.Scopes;
        if (!McpToolRules.HaveValidScopes(descriptors, declared))
        {
            throw new InvalidOperationException(McpToolTexts.InvalidToolScopesMessage);
        }

        var sdkTools = server.Value.ToolCollection ?? [];
        if (!McpToolRules.HaveHints(sdkTools))
        {
            throw new InvalidOperationException(McpToolTexts.SdkToolWithoutHintsMessage);
        }

        if (!McpToolRules.SdkToolsFitScopes(sdkTools, declared))
        {
            throw new InvalidOperationException(McpToolTexts.SdkToolWithScopesMessage);
        }

        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
