// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Speech.Correction;
using CogiArt.Common.Api.Speech.PostProcess;

namespace CogiArt.Common.Demo.Api.FakeStt;

/// <summary>
/// Gives the library the demo's model of the merged post-processing (<c>Demo:Speech:PostProcessing=Merged</c>), by
/// <c>Demo:Speech:CorrectionMode</c> read at every call like the correction model: <c>fix</c> (or nothing) the quick smoothing model,
/// <c>slow</c> the slow one, <c>off</c> none (the text stays as recognised).
/// </summary>
/// <param name="configuration">Holds the mode</param>
public sealed class DemoPostProcessModelResolver(IConfiguration configuration) : ISpeechPostProcessModelResolver
{
    public Task<ISpeechCorrectionModel?> ResolveAsync(CancellationToken cancellationToken)
    {
        var mode = configuration[DemoSettings.CorrectionModeKey]?.Trim().ToLowerInvariant() ?? DemoCorrectionMode.Fix;
        ISpeechCorrectionModel? model = mode switch
        {
            DemoCorrectionMode.Off => null,
            DemoCorrectionMode.Slow => new DemoCorrectionModel(slow: true, smooth: true),
            _ => new DemoCorrectionModel(slow: false, smooth: true),
        };
        return Task.FromResult(model);
    }
}
