// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;

namespace CogiArt.Common.Api.Retention;

/// <summary>The stored setting and its rules: longer counts at once, shorter after <see cref="ShorteningDelay"/>.</summary>
/// <param name="Days">The value stored as in force</param>
/// <param name="PendingDays">A shorter value waiting</param>
/// <param name="PendingFromUtc">From when the waiting value counts</param>
/// <param name="Chosen">Whether the owner chose <paramref name="Days"/>; false is the default nobody chose</param>
internal sealed record ConversationRetentionState(
    int Days, int? PendingDays = null, DateTime? PendingFromUtc = null, bool Chosen = true)
{
    internal static readonly TimeSpan ShorteningDelay = TimeSpan.FromHours(24);

    internal static readonly ConversationRetentionState Default =
        new(KcConversationRetention.DefaultDays, Chosen: false);

    private bool HasPending => PendingDays is { } pending && KcConversationRetention.IsChoice(pending) && PendingFromUtc is not null;

    /// <returns>Null when the value that counts is none of the choices</returns>
    internal int? InForce(DateTime nowUtc)
    {
        var days = IsDue(nowUtc) ? PendingDays!.Value : Days;
        return KcConversationRetention.IsChoice(days) ? days : null;
    }

    /// <summary>Whether the owner chose the value that counts.</summary>
    internal bool IsChosen(DateTime nowUtc) => Chosen || IsDue(nowUtc);

    private bool IsDue(DateTime nowUtc) => HasPending && PendingFromUtc <= nowUtc;

    internal ConversationRetentionState? Waiting(DateTime nowUtc) => HasPending && PendingFromUtc > nowUtc ? this : null;

    internal ConversationRetentionState Request(int days, DateTime nowUtc)
    {
        // A stored value nobody can read counts as the longest, so what replaces it waits like any shorter one.
        var current = InForce(nowUtc) ?? KcConversationRetention.Choices.Max();
        return days < current
            ? new ConversationRetentionState(current, days, nowUtc + ShorteningDelay, IsChosen(nowUtc))
            : new ConversationRetentionState(days);
    }

    internal ConversationRetentionState TakeBack(DateTime nowUtc) =>
        new(InForce(nowUtc) ?? KcConversationRetention.Choices.Max(), Chosen: IsChosen(nowUtc));
}
