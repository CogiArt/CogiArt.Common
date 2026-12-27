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

    private readonly ConcurrentDictionary<(Guid Link, AboutMeField Field), (string? Value, DateTimeOffset Read)> held = new();

    public bool TryGet(Guid link, AboutMeField field, out string? value)
    {
        value = null;
        if (!held.TryGetValue((link, field), out var entry) || time.GetUtcNow() - entry.Read >= Lifetime)
        {
            return false;
        }

        value = entry.Value;
        return true;
    }

    public void Keep(Guid link, AboutMeField field, string? value) => held[(link, field)] = (value, time.GetUtcNow());

    public void Forget(Guid link, AboutMeField field) => held.TryRemove((link, field), out _);
}
