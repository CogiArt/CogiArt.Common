// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Common.Api.Mcp.Tokens;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Klacks.Common.Api.Mcp;

/// <summary>
/// Registers the MCP area when the app switched it on. The visibility hook gets the default (own tokens) only when the app registered
/// none.
/// </summary>
internal static class McpServiceCollectionExtensions
{
    internal static IServiceCollection AddKlacksCommonMcp<TContext>(this IServiceCollection services)
        where TContext : DbContext
    {
        services.TryAddScoped<IMcpTokenVisibility, OwnMcpTokenVisibility>();
        services.AddScoped<IMcpTokenRepository, McpTokenRepository<TContext>>();
        services.AddScoped<McpTokenService>();
        return services;
    }
}
