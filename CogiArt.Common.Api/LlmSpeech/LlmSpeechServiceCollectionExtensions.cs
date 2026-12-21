// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Speech.Cloud;
using CogiArt.Common.Api.Speech.Correction;
using CogiArt.Common.Api.Speech.PostProcess;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace CogiArt.Common.Api.LlmSpeech;

/// <summary>
/// Makes the LLM area the speech area's default for the correction model (<see cref="LlmTaskSpeechCorrectionModelResolver"/>), the
/// model of the merged post-processing (<see cref="LlmTaskSpeechPostProcessModelResolver"/>) and the
/// cloud keys (<see cref="StoredKeyCloudSpeechProviderClient"/>); called by <c>AddCogiArtCommon</c> only when the app switched the LLM
/// area on, after the app's registrations and before the speech area, so an app's own resolver or source registered before
/// <c>AddCogiArtCommon</c> wins. Without the LLM area the speech area keeps its own defaults (no correction, no cloud model).
/// </summary>
internal static class LlmSpeechServiceCollectionExtensions
{
    internal static IServiceCollection AddCogiArtCommonLlmSpeech(this IServiceCollection services)
    {
        services.TryAddScoped<ISpeechCorrectionModelResolver, LlmTaskSpeechCorrectionModelResolver>();
        services.TryAddScoped<ISpeechPostProcessModelResolver, LlmTaskSpeechPostProcessModelResolver>();
        services.TryAddScoped<ICloudSpeechProviderSource, StoredKeyCloudSpeechProviderClient>();
        return services;
    }
}
