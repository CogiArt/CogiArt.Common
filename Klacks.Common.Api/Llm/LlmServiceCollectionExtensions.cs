// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Common.Api.Core.Usage;
using Klacks.Common.Api.Llm.Audit;
using Klacks.Common.Api.Llm.Clients;
using Klacks.Common.Api.Llm.Discovery;
using Klacks.Common.Api.Llm.Providers;
using Klacks.Common.Api.Llm.Secrets;
using Klacks.Common.Api.Llm.Settings;
using Klacks.Common.Api.Llm.Sync;
using Klacks.Common.Api.Llm.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Klacks.Common.Api.Llm;

/// <summary>
/// Registers the LLM area over the app's database context; called by <c>AddKlacksCommon</c> before the speech area, only when the app
/// switched the area on (<see cref="KcLlmOptions.Enabled"/>). The ports get
/// their default only when the app registered none: <see cref="ISecretProtector"/> (Data Protection under the app's purpose),
/// <see cref="ILlmProviderChangeAudit"/> (no record), <see cref="ILlmProviderWebSearch"/> (not available),
/// <see cref="ILlmUsageMeter"/> (no budget) and <see cref="ILlmHttpClientCustomizer"/> (no extra rules). Everything that reads the
/// tables is scoped; the endpoint rule, the declared tasks and the gate of the model update live once per process.
/// </summary>
internal static class LlmServiceCollectionExtensions
{
    internal static IServiceCollection AddKlacksCommonLlm<TContext>(this IServiceCollection services)
        where TContext : DbContext
    {
        services.TryAddSingleton<ISecretProtector, DataProtectionSecretProtector>();
        services.TryAddScoped<ILlmProviderChangeAudit, NoLlmProviderChangeAudit>();
        services.TryAddScoped<ILlmProviderWebSearch, NoLlmProviderWebSearch>();
        services.TryAddScoped<ILlmUsageMeter, UnlimitedLlmUsageMeter>();
        services.AddKlacksCommonLlmHttpClients();

        services.AddSingleton<LlmEndpointPolicy>();
        services.AddSingleton<LlmTaskRegistry>();
        services.AddSingleton<ILlmModelSyncGate, LlmModelSyncGate>();

        services.AddScoped<ILlmSettingsRepository, LlmSettingsRepository<TContext>>();
        services.AddScoped<ILlmTaskModelRepository, LlmTaskModelRepository<TContext>>();
        services.AddScoped<ILlmModelSyncLogRepository, LlmModelSyncLogRepository<TContext>>();
        services.AddSingleton<UnreadableKeyLog>();
        services.AddScoped<LlmModelUsability>();
        services.AddScoped<LlmProviderFactory>();
        services.AddScoped<ILlmProviderFactory>(provider => provider.GetRequiredService<LlmProviderFactory>());
        services.AddScoped<LlmProviderPresetSeeder>();
        services.AddScoped<LlmProviderService>();
        services.AddScoped<LlmModelService>();
        services.AddScoped<LlmTaskModelService>();
        services.AddScoped<ConnectivityProbeLlmProviderClient>();
        services.AddScoped<LlmProviderDiscoveryService>();
        services.AddScoped<ILlmModelEndpointClient, ModelEndpointLlmProviderClient>();
        services.AddScoped<LlmModelSyncService>();
        return services;
    }
}
