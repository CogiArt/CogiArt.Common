// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.McpClient.Address;
using CogiArt.Common.Api.McpClient.Remote;
using CogiArt.Common.Api.McpClient.Run;
using CogiArt.Common.Api.McpClient.Service;
using CogiArt.Common.Api.McpClient.Store;
using CogiArt.Common.Api.McpClient.Tools;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace CogiArt.Common.Api.McpClient;

/// <summary>
/// Registers the McpClient area when the app switched it on (together with the Auth area): the store over the app's context (an app may
/// register its own <see cref="IMcpClientRepository"/> first), the token protector over the app's Data Protection, the reader of the
/// app's own addresses, the owner's connection service, the named HTTP client with its slots and the remote client, the
/// audit HMAC, the run registry, <see cref="IKcMcpClientService"/> and the audit sweep; the SDK's log
/// category is switched off (it would name methods and tools).
/// </summary>
internal static class McpClientServiceCollectionExtensions
{
    private const string ModelContextProtocolCategory = "ModelContextProtocol";

    internal static IServiceCollection AddCogiArtCommonMcpClient<TContext>(this IServiceCollection services)
        where TContext : DbContext
    {
        services.TryAddScoped<IMcpClientRepository, McpClientRepository<TContext>>();
        services.TryAddSingleton<McpClientTokenProtector>();
        services.TryAddSingleton<McpClientSelfAddressReader>();
        services.TryAddScoped<McpClientConnectionService>();
        services.TryAddScoped<McpClientTokenRenewalService>();
        services.TryAddScoped<McpClientSetupService>();
        services.TryAddScoped<McpClientSeparation>();
        services.TryAddScoped<McpClientToolService>();
        services.TryAddSingleton<McpClientConcurrencyGate>();
        services.TryAddSingleton<RemoteMcpServerClient>();
        services.AddMcpClientHttpClient();
        services.TryAddSingleton<McpClientAuditKeyCache>();
        services.TryAddScoped(provider => new McpClientAuditHmac(
            new McpClientAuditKeyStore<TContext>(provider.GetRequiredService<TContext>()), provider.GetRequiredService<IDataProtectionProvider>(),
            provider.GetRequiredService<McpClientAuditKeyCache>(), provider.GetRequiredService<TimeProvider>()));
        services.TryAddSingleton<McpClientRunRegistry>();
        services.TryAddSingleton<IMcpClientResultFramer, McpClientResultFramer>();
        services.TryAddScoped<IKcMcpClientService, McpClientService>();
        services.AddHostedService<McpClientAuditSweepService>();
        services.AddLogging(logging => logging.AddFilter(ModelContextProtocolCategory, LogLevel.None));
        return services;
    }
}
