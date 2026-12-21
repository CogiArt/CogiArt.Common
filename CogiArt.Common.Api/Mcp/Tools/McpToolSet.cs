// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.Extensions.DependencyInjection;

namespace CogiArt.Common.Api.Mcp.Tools;

/// <summary>
/// All app tools of one service scope: the tools registered one by one, then the tools of every <see cref="IKcMcpToolSource"/>, in
/// registration order.
/// </summary>
internal static class McpToolSet
{
    /// <param name="tools">The tools registered one by one</param>
    /// <param name="sources">The registered tool sources</param>
    internal static IReadOnlyList<IKcMcpTool> Of(IEnumerable<IKcMcpTool> tools, IEnumerable<IKcMcpToolSource> sources) =>
        tools.Concat(sources.SelectMany(source => source.Tools)).ToList();

    /// <param name="services">The services of one scope</param>
    internal static IReadOnlyList<IKcMcpTool> Of(IServiceProvider services) =>
        Of(services.GetServices<IKcMcpTool>(), services.GetServices<IKcMcpToolSource>());
}
