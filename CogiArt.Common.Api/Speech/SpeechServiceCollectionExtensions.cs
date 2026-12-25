// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core.Usage;
using CogiArt.Common.Api.Speech.Cleanup;
using CogiArt.Common.Api.Speech.Cloud;
using CogiArt.Common.Api.Speech.Correction;
using CogiArt.Common.Api.Speech.Glossary;
using CogiArt.Common.Api.Speech.Install;
using CogiArt.Common.Api.Speech.PostProcess;
using CogiArt.Common.Api.Speech.Settings;
using CogiArt.Common.Api.Speech.Status;
using CogiArt.Common.Api.Speech.Stt;
using CogiArt.Common.Api.Speech.Synthesis;
using CogiArt.Common.Api.Speech.Transcription;
using CogiArt.Common.Api.Speech.Voice;
using CogiArt.Common.Api.AppLink.Sections;
using CogiArt.Common.Api.Speech.Shared;
using CogiArt.Common.Api.Speech.Shared.Consent;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace CogiArt.Common.Api.Speech;

/// <summary>
/// Registers the speech area over the app's database context; called by <c>AddCogiArtCommon</c>. The port
/// <see cref="ICloudSpeechProviderSource"/> gets its default only when the app registered none; so do the ports of the post-processing
/// (<see cref="ISpeechCorrectionModelResolver"/> and <see cref="ISpeechPostProcessModelResolver"/>: no model, <see cref="ISpeechGlossaryNameSource"/>: no names, <see cref="ILlmUsageMeter"/>:
/// no budget) and of the voice (<see cref="ISpokenTextFilter"/>: no filter). The background installation of the speech models
/// (<see cref="SpeechModelInstallService"/>) is a hosted service of the area, so it runs in every host that has the area, except one that
/// only holds the settings (<see cref="KcSpeechOptions.SettingsOnly"/>).
/// </summary>
internal static class SpeechServiceCollectionExtensions
{
    internal static IServiceCollection AddCogiArtCommonSpeech<TContext>(this IServiceCollection services, bool settingsOnly)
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
        services.AddScoped<SpeechModelInstallRequestService>();
        if (!settingsOnly)
        {
            services.AddHostedService<SpeechModelInstallService>();
        }

        services.AddScoped<CloudSpeechProviders>();
        services.TryAddScoped<IAppLinkSharedContent, NoAppLinkSharedContent>();
        services.AddScoped<SharedSpeechReader>();
        services.AddScoped<SpeechCloudConsents>();
        services.AddScoped<SharedSpeechGate>();
        services.AddScoped(provider => new SharedSpeechConsentService(
            provider.GetRequiredService<SpeechSettingsRepository<TContext>>(), provider.GetRequiredService<SharedSpeechReader>(),
            provider.GetRequiredService<SharedSpeechGate>()));
        services.AddScoped<SpeechSettingsRepository<TContext>>();
        services.AddScoped<ISpeechSettingsRepository>(provider => new SharedSpeechSettingsRepository(
            provider.GetRequiredService<SpeechSettingsRepository<TContext>>(), provider.GetRequiredService<SharedSpeechReader>(),
            provider.GetRequiredService<SharedSpeechGate>()));
        services.TryAddEnumerable(ServiceDescriptor.Scoped<IAppLinkSectionSource, SpeechSectionSource>());
        services.TryAddEnumerable(ServiceDescriptor.Scoped<IAppLinkSectionSource, SpeechGlossarySectionSource>());
        services.TryAddEnumerable(ServiceDescriptor.Scoped<IAppLinkSectionConsumer, SpeechGlossarySectionConsumer>());
        services.AddScoped<SharedGlossaryReader>();
        services.TryAddEnumerable(ServiceDescriptor.Scoped<IAppLinkSectionConsumer, SpeechSectionConsumer>());
        services.AddScoped<ISpeechGlossaryRepository, SpeechGlossaryRepository<TContext>>();
        services.AddScoped<ISpeechSettingsLock, SpeechSettingsLock<TContext>>();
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
