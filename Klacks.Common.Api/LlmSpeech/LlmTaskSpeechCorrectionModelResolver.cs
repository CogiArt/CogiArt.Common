// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Common.Api.Llm;
using Klacks.Common.Api.Llm.Providers;
using Klacks.Common.Api.Llm.Tasks;
using Klacks.Common.Api.Speech.Correction;

namespace Klacks.Common.Api.LlmSpeech;

/// <summary>
/// The default correction model of an app that keeps its models in the library: the model of the task
/// <see cref="LlmTaskKeys.SpeechCorrection"/> when the app declared that task (falling back to the default model when the task's model
/// is not usable), otherwise the default model; null when no model is usable, so the correction is skipped. The text goes to the model
/// unmasked: an app that must mask names registers its own <see cref="ISpeechCorrectionModelResolver"/> before <c>AddKlacksCommon</c>.
/// </summary>
/// <param name="factory">Resolves the model and its provider at the moment of the call</param>
/// <param name="registry">The tasks the app declared</param>
public sealed class LlmTaskSpeechCorrectionModelResolver(ILlmProviderFactory factory, LlmTaskRegistry registry) : ISpeechCorrectionModelResolver
{
    public async Task<ISpeechCorrectionModel?> ResolveAsync(CancellationToken cancellationToken)
    {
        var llm = registry.IsDeclared(LlmTaskKeys.SpeechCorrection)
            ? await factory.ResolveForTaskAsync(LlmTaskKeys.SpeechCorrection, cancellationToken)
            : await factory.ResolveDefaultAsync(cancellationToken);
        return llm is null ? null : new LlmSpeechCorrectionModel(llm);
    }
}
