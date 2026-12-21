// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Speech.Correction;

namespace CogiArt.Common.Api.Speech.PostProcess;

/// <summary>
/// The default post-processing resolver of an app without the LLM area: it finds no model, so the merged post-processing is skipped.
/// </summary>
public sealed class NoSpeechPostProcessModel : ISpeechPostProcessModelResolver
{
    public Task<ISpeechCorrectionModel?> ResolveAsync(CancellationToken cancellationToken) => Task.FromResult<ISpeechCorrectionModel?>(null);
}
