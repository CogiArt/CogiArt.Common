// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Speech.Correction;

namespace CogiArt.Common.Demo.Api.FakeStt;

/// <summary>
/// Gives the library the demo's correction model, by <c>Demo:Speech:CorrectionMode</c> read at every call: <c>fix</c> (or nothing) the
/// quick model, <c>slow</c> the slow one, <c>off</c> none.
/// </summary>
/// <param name="configuration">Holds the mode</param>
public sealed class DemoCorrectionModelResolver(IConfiguration configuration) : ISpeechCorrectionModelResolver
{
    public Task<ISpeechCorrectionModel?> ResolveAsync(CancellationToken cancellationToken)
    {
        var mode = configuration[DemoSettings.CorrectionModeKey]?.Trim().ToLowerInvariant() ?? DemoCorrectionMode.Fix;
        ISpeechCorrectionModel? model = mode switch
        {
            DemoCorrectionMode.Off => null,
            DemoCorrectionMode.Slow => new DemoCorrectionModel(slow: true),
            _ => new DemoCorrectionModel(slow: false),
        };
        return Task.FromResult(model);
    }
}
