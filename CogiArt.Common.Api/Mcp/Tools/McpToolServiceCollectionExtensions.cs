// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.Extensions.DependencyInjection;

namespace CogiArt.Common.Api.Mcp.Tools;

/// <summary>
/// Registers an app tool, or a source of app tools (<see cref="IKcMcpToolSource"/>), for the MCP route (scoped). The tool states its hints in its descriptor; the start check refuses broken ones.
/// </summary>
public static class McpToolServiceCollectionExtensions
{
    public static IServiceCollection AddCogiArtCommonMcpTool<TTool>(this IServiceCollection services)
        where TTool : class, IKcMcpTool => services.AddScoped<IKcMcpTool, TTool>();

    /// <summary>Registers a source of app tools that are only known when the services exist (scoped).</summary>
    public static IServiceCollection AddCogiArtCommonMcpToolSource<TSource>(this IServiceCollection services)
        where TSource : class, IKcMcpToolSource => services.AddScoped<IKcMcpToolSource, TSource>();
}
