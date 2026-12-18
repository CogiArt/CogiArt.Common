// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Common.Api.Core.Usage;
using Klacks.Common.Api.Speech.Cleanup;
using Klacks.Common.Api.Speech.Cloud;
using Klacks.Common.Api.Speech.Correction;
using Klacks.Common.Api.Speech.Glossary;
using Klacks.Common.Api.Speech.Install;
using Klacks.Common.Api.Speech.PostProcess;
using Klacks.Common.Api.Speech.Settings;
using Klacks.Common.Api.Speech.Status;
using Klacks.Common.Api.Speech.Stt;
using Klacks.Common.Api.Speech.Synthesis;
using Klacks.Common.Api.Speech.Transcription;
using Klacks.Common.Api.Speech.Voice;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Klacks.Common.Api.Speech;

/// <summary>
/// Registers the speech area over the app's database context; called by <c>AddKlacksCommon</c>. The port
/// <see cref="ICloudSpeechProviderSource"/> gets its default only when the app registered none; so do the ports of the post-processing
/// (<see cref="ISpeechCorrectionModelResolver"/> and <see cref="ISpeechPostProcessModelResolver"/>: no model, <see cref="ISpeechGlossaryNameSource"/>: no names, <see cref="ILlmUsageMeter"/>:
/// no budget) and of the voice (<see cref="ISpokenTextFilter"/>: no filter). The background installation of the speech models
/// (<see cref="SpeechModelInstallService"/>) is a hosted service of the area, so it runs in every host that has the area.
/// </summary>
internal static class SpeechServiceCollectionExtensions
{
    internal static IServiceCollection AddKlacksCommonSpeech<TContext>(this IServiceCollection services)
        where TContext : DbContext
    {
        services.TryAddScoped<ICloudSpeechProviderSource, NoCloudSpeechProviders>();
        services.TryAddScoped<ISpeechCorrectionModelResolver, NoSpeechCorrectionModel>();
        services.TryAddScoped<ISpeechPostProcessModelResolver, NoSpeechPostProcessModel>();
        services.TryAddScoped<ISpeechGlossaryNameSource, NoSpeechGlossaryNames>();
        services.TryAddScoped<ILlmUsageMeter, UnlimitedLlmUsageMeter>();
        services.TryAddScoped<ISpokenTextFilter, NoSpokenTextFilter>();
        services.AddScoped<ISpeechCleaner, SpeechCleaner>();
        services.AddScoped<ISpeechAiCorrector, SpeechAiCorrector>();
        services.AddScoped<ISpeechPostProcessor, SpeechPostProcessor>();
        services.AddSingleton<LocalSpeechTarget>();
        services.AddLocalSttHttpClient();
        services.AddLocalCleanupHttpClient();
        services.AddSingleton<LocalSttClient>();
        services.AddSingleton<ILocalSttClient>(provider => provider.GetRequiredService<LocalSttClient>());
        services.AddSingleton<ILocalSpeechModelsClient>(provider => provider.GetRequiredService<LocalSttClient>());
        services.AddSingleton<ILocalCleanupClient, LocalCleanupClient>();
        services.AddSingleton<SpeechCleanupSlownessTally>();
        services.AddSingleton<SpeechModelInstallStatus>();
        services.AddSingleton<SpeechModelInstallTrigger>();
        services.AddSingleton<SpeechModelInstallRetryHint>();
        services.AddSingleton<SpeechModelInventory>();
        services.AddScoped<SpeechModelInstaller>();
        services.AddHostedService<SpeechModelInstallService>();
        services.AddScoped<CloudSpeechProviders>();
        services.AddScoped<ISpeechSettingsRepository, SpeechSettingsRepository<TContext>>();
        services.AddScoped<ISpeechGlossaryRepository, SpeechGlossaryRepository<TContext>>();
        services.AddScoped<SpeechSettingsService>();
        services.AddScoped<SpeechStatusService>();
        services.AddScoped<SpeechGlossaryService>();
        services.AddScoped<ICloudSttClient, CloudSttClient>();
        services.AddScoped<ISpeechTranscriptRefiner, SpeechTranscriptRefiner>();
        services.AddScoped<SpeechTranscriptionService>();
        services.AddScoped<SpokenTextPreparer>();
        services.AddScoped<ILocalTtsClient, LocalTtsClient>();
        services.AddScoped<SpeechSynthesisService>();
        services.AddScoped<VoiceStatusService>();
        services.AddScoped<SpeechVoiceSettingsService>();
        return services;
    }
}
