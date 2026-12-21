// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Llm;
using CogiArt.Common.Api.Llm.Providers;
using CogiArt.Common.Api.Llm.Tasks;
using CogiArt.Common.Api.Speech.Correction;

namespace CogiArt.Common.Api.LlmSpeech;

/// <summary>
/// The default correction model of an app that keeps its models in the library: only the model the owner chose for the task
/// <see cref="LlmTaskKeys.SpeechCorrection"/>, and only while it is usable. Without that task, without a choice or when the chosen
/// model is not usable (switched off, deleted, provider off, key missing or not decryptable) it is null and the correction is skipped;
/// it never falls back to the default model, which may be a slow cloud model the owner did not pick for dictated text. The text goes to the model
/// unmasked: an app that must mask names registers its own <see cref="ISpeechCorrectionModelResolver"/> before <c>AddCogiArtCommon</c>.
/// </summary>
/// <param name="factory">Resolves the model and its provider at the moment of the call</param>
/// <param name="registry">The tasks the app declared</param>
public sealed class LlmTaskSpeechCorrectionModelResolver(ILlmProviderFactory factory, LlmTaskRegistry registry) : ISpeechCorrectionModelResolver
{
    public async Task<ISpeechCorrectionModel?> ResolveAsync(CancellationToken cancellationToken)
    {
        var llm = registry.IsDeclared(LlmTaskKeys.SpeechCorrection)
            ? await factory.ResolveForTaskAsync(LlmTaskKeys.SpeechCorrection, cancellationToken)
            : null;
        return llm is null ? null : new LlmSpeechCorrectionModel(llm);
    }
}
