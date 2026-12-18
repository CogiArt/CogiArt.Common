// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Common.Api.McpClient.Address;
using Klacks.Common.Api.McpClient.Service;
using Klacks.Common.Api.McpClient.Store;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Klacks.Common.Api.McpClient;

/// <summary>
/// Registers the McpClient area when the app switched it on (together with the Auth area): the store over the app's context (an app may
/// register its own <see cref="IMcpClientRepository"/> first), the token protector over the app's Data Protection, the reader of the
/// app's own addresses and the owner's connection service.
/// </summary>
internal static class McpClientServiceCollectionExtensions
{
    internal static IServiceCollection AddKlacksCommonMcpClient<TContext>(this IServiceCollection services)
        where TContext : DbContext
    {
        services.TryAddScoped<IMcpClientRepository, McpClientRepository<TContext>>();
        services.TryAddSingleton<McpClientTokenProtector>();
        services.TryAddSingleton<McpClientSelfAddressReader>();
        services.TryAddScoped<McpClientConnectionService>();
        return services;
    }
}
