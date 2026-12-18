// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.Extensions.DependencyInjection;

namespace Klacks.Common.Api.Mcp.Tools;

/// <summary>
/// Registers an app tool for the MCP route (scoped). The tool states its hints in its descriptor; the start check refuses broken ones.
/// </summary>
public static class McpToolServiceCollectionExtensions
{
    public static IServiceCollection AddKlacksCommonMcpTool<TTool>(this IServiceCollection services)
        where TTool : class, IKcMcpTool => services.AddScoped<IKcMcpTool, TTool>();
}
