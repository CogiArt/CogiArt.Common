// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Concurrent;

namespace CogiArt.Common.Api.AboutMe;

/// <summary>
/// What the house last answered, for sixty seconds and in memory only, so it is gone soon after a change or deletion there. Keyed by
/// the link, so nothing of an earlier house is used for a new one. Until a house answered for the first time, a failure counts for a few
/// seconds only: whoever starts the house and asks again is not told the same once more.
/// </summary>
/// <param name="time">The clock</param>
public sealed class AboutMeMemory(TimeProvider time)
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromSeconds(60);

    /// <summary>How long a failure counts while nothing was ever read.</summary>
    public static readonly TimeSpan FirstFailureLifetime = TimeSpan.FromSeconds(5);

    private readonly ConcurrentDictionary<(Guid Link, AboutMeKind Kind), (IReadOnlyList<string> Value, bool Unreachable, DateTimeOffset Read)> held = new();
    private readonly ConcurrentDictionary<Guid, bool> answered = new();

    public bool TryGet(Guid link, AboutMeKind kind, out IReadOnlyList<string> value, out bool unreachable)
    {
        value = [];
        unreachable = false;
        if (!held.TryGetValue((link, kind), out var entry)
            || time.GetUtcNow() - entry.Read >= (entry.Unreachable && !answered.ContainsKey(link) ? FirstFailureLifetime : Lifetime))
        {
            return false;
        }

        value = entry.Value;
        unreachable = entry.Unreachable;
        return true;
    }

    /// <summary>True while a failure to read from this house still counts, so that nobody waits for it a second time.</summary>
    internal bool IsAway(Guid link) =>
        held.Keys.Any(key => key.Link == link && TryGet(link, key.Kind, out _, out var unreachable) && unreachable);

    public void Keep(Guid link, AboutMeKind kind, IReadOnlyList<string> value, bool unreachable)
    {
        held[(link, kind)] = (value, unreachable, time.GetUtcNow());
        if (!unreachable)
        {
            answered[link] = true;
        }
    }

    public void Forget(Guid link, AboutMeKind kind) => held.TryRemove((link, kind), out _);
}
