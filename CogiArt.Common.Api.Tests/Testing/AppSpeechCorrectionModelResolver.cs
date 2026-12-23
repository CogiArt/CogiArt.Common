// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Speech.Correction;

namespace CogiArt.Common.Api.Tests.Testing;

/// <summary>
/// An app's own correction model resolver in a test: it knows the given model, or none.
/// </summary>
internal sealed class AppSpeechCorrectionModelResolver(ISpeechCorrectionModel? model = null) : ISpeechCorrectionModelResolver
{
    public Task<ISpeechCorrectionModel?> ResolveAsync(CancellationToken cancellationToken) => Task.FromResult(model);
}
