// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core.Usage;
using CogiArt.Common.Api.Llm.Audit;
using CogiArt.Common.Api.Llm.Clients;
using CogiArt.Common.Api.Llm.Discovery;
using CogiArt.Common.Api.Llm.Outgoing;
using CogiArt.Common.Api.Llm.Providers;
using CogiArt.Common.Api.Llm.Secrets;
using CogiArt.Common.Api.Llm.Settings;
using CogiArt.Common.Api.Llm.Sync;
using CogiArt.Common.Api.Llm.Tasks;
using CogiArt.Common.Api.Llm.Usage;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace CogiArt.Common.Api.Llm;

/// <summary>
/// Registers the LLM area over the app's database context; called by <c>AddCogiArtCommon</c> before the speech area, only when the app
/// switched the area on (<see cref="KcLlmOptions.Enabled"/>). The ports get
/// their default only when the app registered none: <see cref="ISecretProtector"/> (Data Protection under the app's purpose),
/// <see cref="ILlmProviderChangeAudit"/> (no record), <see cref="ILlmProviderWebSearch"/> (not available),
/// <see cref="ILlmUsageMeter"/> (no budget) and <see cref="ILlmHttpClientCustomizer"/> (no extra rules). Everything that reads the
/// tables is scoped; the daily count (store and recorder) only with <see cref="KcLlmOptions.CountDailyUsage"/>; the endpoint rule, the declared tasks and the gate of the model update live once per process.
/// </summary>
internal static class LlmServiceCollectionExtensions
{
    internal static IServiceCollection AddCogiArtCommonLlm<TContext>(this IServiceCollection services, bool countDailyUsage)
        where TContext : DbContext
    {
        services.TryAddSingleton<ISecretProtector, DataProtectionSecretProtector>();
        services.TryAddScoped<ILlmProviderChangeAudit, NoLlmProviderChangeAudit>();
        services.TryAddScoped<ILlmProviderWebSearch, NoLlmProviderWebSearch>();
        services.TryAddScoped<ILlmUsageMeter, UnlimitedLlmUsageMeter>();
        services.AddCogiArtCommonLlmHttpClients();

        services.AddSingleton<LlmEndpointPolicy>();
        services.AddSingleton<LlmTaskRegistry>();
        services.AddSingleton<ILlmModelSyncGate, LlmModelSyncGate>();

        services.AddScoped<ILlmSettingsRepository, LlmSettingsRepository<TContext>>();
        services.AddScoped<ILlmTaskModelRepository, LlmTaskModelRepository<TContext>>();
        services.AddScoped<ILlmModelSyncLogRepository, LlmModelSyncLogRepository<TContext>>();
        services.AddSingleton<UnreadableKeyLog>();
        services.TryAddScoped<ILlmProviderRest, NoLlmProviderRest>();
        services.AddScoped<LlmModelUsability>();
        services.AddScoped<LlmProviderFactory>();
        services.AddScoped<ILlmProviderFactory>(provider => provider.GetRequiredService<LlmProviderFactory>());
        services.AddScoped<LlmProviderPresetSeeder>();
        services.AddScoped<LlmProviderService>();
        services.AddScoped<LlmModelService>();
        services.AddScoped<LlmTaskModelService>();
        services.AddSingleton<LlmChoiceGate>();
        services.AddScoped<LlmEffectiveModelsReader>();
        services.AddScoped<ConnectivityProbeLlmProviderClient>();
        services.AddScoped<LlmProviderDiscoveryService>();
        services.AddScoped<ILlmModelEndpointClient, ModelEndpointLlmProviderClient>();
        services.AddScoped<LlmModelSyncService>();
        services.AddScoped<LlmDailyUsageReader>();
        if (countDailyUsage)
        {
            services.AddScoped<ILlmDailyUsageStore, LlmDailyUsageStore<TContext>>();
            services.TryAddSingleton<ILlmCallRecorder, LlmDailyUsageRecorder>();
        }

        return services;
    }
}
