// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Llm;
using CogiArt.Common.Api.Llm.Providers;
using CogiArt.Common.Api.Llm.Tasks;
using CogiArt.Common.Api.Speech.Correction;
using CogiArt.Common.Api.Speech.PostProcess;

namespace CogiArt.Common.Api.LlmSpeech;

/// <summary>
/// The default model of the merged speech post-processing of an app that keeps its models in the library: only the model the owner
/// chose for the task <see cref="LlmTaskKeys.SpeechPostProcess"/>, and only while it is usable. Without that task, without a choice or
/// when the chosen model is not usable it is null and the text stays as recognised; it never falls back to the default model. The text
/// goes to the model unmasked: an app that must mask names registers its own <see cref="ISpeechPostProcessModelResolver"/> before
/// <c>AddCogiArtCommon</c>.
/// </summary>
/// <param name="factory">Resolves the model and its provider at the moment of the call</param>
/// <param name="registry">The tasks the app declared</param>
public sealed class LlmTaskSpeechPostProcessModelResolver(ILlmProviderFactory factory, LlmTaskRegistry registry) : ISpeechPostProcessModelResolver
{
    public async Task<ISpeechCorrectionModel?> ResolveAsync(CancellationToken cancellationToken)
    {
        var llm = registry.IsDeclared(LlmTaskKeys.SpeechPostProcess)
            ? await factory.ResolveForTaskAsync(LlmTaskKeys.SpeechPostProcess, cancellationToken)
            : null;
        return llm is null ? null : new LlmSpeechCorrectionModel(llm);
    }
}
