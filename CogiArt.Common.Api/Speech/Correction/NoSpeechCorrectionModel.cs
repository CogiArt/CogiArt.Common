// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Speech.Correction;

/// <summary>
/// The default resolver of an app without a correction model: it finds none, so every correction is skipped and nothing is charged.
/// </summary>
public sealed class NoSpeechCorrectionModel : ISpeechCorrectionModelResolver
{
    public Task<ISpeechCorrectionModel?> ResolveAsync(CancellationToken cancellationToken) => Task.FromResult<ISpeechCorrectionModel?>(null);
}
