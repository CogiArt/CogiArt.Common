// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Tests.Testing;

/// <summary>A wall clock that can be set to any time, also backwards, next to a timestamp that only moves forward.</summary>
/// <param name="start">The first wall clock time</param>
internal sealed class SettableClockTimeProvider(DateTimeOffset start) : TimeProvider
{
    private long _elapsed;

    internal DateTimeOffset Wall { get; set; } = start;

    public override long TimestampFrequency => TimeSpan.TicksPerSecond;

    public override long GetTimestamp() => _elapsed;

    public override DateTimeOffset GetUtcNow() => Wall;

    internal void Pass(TimeSpan time)
    {
        _elapsed += time.Ticks;
        Wall += time;
    }
}
