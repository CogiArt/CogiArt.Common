// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Concurrent;

namespace CogiArt.Common.Api.AboutMe;

/// <summary>
/// What the house last answered, for sixty seconds and in memory only, so it is gone soon after a change or deletion there. Keyed by
/// the link, so nothing of an earlier house is used for a new one.
/// </summary>
/// <param name="time">The clock</param>
public sealed class AboutMeMemory(TimeProvider time)
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromSeconds(60);

    private readonly ConcurrentDictionary<(Guid Link, AboutMeKind Kind), (IReadOnlyList<string> Value, bool Unreachable, DateTimeOffset Read)> held = new();

    public bool TryGet(Guid link, AboutMeKind kind, out IReadOnlyList<string> value, out bool unreachable)
    {
        value = [];
        unreachable = false;
        if (!held.TryGetValue((link, kind), out var entry) || time.GetUtcNow() - entry.Read >= Lifetime)
        {
            return false;
        }

        value = entry.Value;
        unreachable = entry.Unreachable;
        return true;
    }

    public void Keep(Guid link, AboutMeKind kind, IReadOnlyList<string> value, bool unreachable) =>
        held[(link, kind)] = (value, unreachable, time.GetUtcNow());

    public void Forget(Guid link, AboutMeKind kind) => held.TryRemove((link, kind), out _);
}
