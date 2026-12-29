// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;

namespace CogiArt.Common.Api.Retention;

/// <summary>
/// The stored setting and its rules: longer counts at once, shorter after <see cref="ShorteningDelay"/>. The house keeps it as its
/// setting; an app that follows a house keeps it with the links the values came from.
/// </summary>
/// <param name="Days">The value stored as in force</param>
/// <param name="PendingDays">A shorter value waiting</param>
/// <param name="PendingFromUtc">From when the waiting value counts</param>
/// <param name="Chosen">Whether the owner chose <paramref name="Days"/>; false is the default nobody chose</param>
/// <param name="LinkId">In a following app: the link <paramref name="Days"/> came from; never one still in preview</param>
/// <param name="PendingLinkId">In a following app: the link the waiting value came from</param>
internal sealed record ConversationRetentionState(
    int Days, int? PendingDays = null, DateTime? PendingFromUtc = null, bool Chosen = true, Guid? LinkId = null,
    Guid? PendingLinkId = null)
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

    internal ConversationRetentionState WithoutWaiting() =>
        this with { PendingDays = null, PendingFromUtc = null, PendingLinkId = null };

    /// <summary>
    /// In a following app: a waiting value counts only while its link is still the present one, and only once this is called; the
    /// clock alone never shortens there.
    /// </summary>
    /// <param name="presentLinkId">The active link; null without one</param>
    /// <param name="nowUtc">Now</param>
    internal ConversationRetentionState Settle(Guid? presentLinkId, DateTime nowUtc)
    {
        if (!HasPending || PendingLinkId != presentLinkId)
        {
            return WithoutWaiting();
        }

        return IsDue(nowUtc) ? new ConversationRetentionState(PendingDays!.Value, LinkId: PendingLinkId) : this;
    }

    /// <summary>
    /// In a following app: what to keep after a house answered with a value. A longer or equal one counts at once, a shorter one
    /// too from the link the value in force came from, because that house has waited already. A shorter one from any other link
    /// waits here; asked again it keeps its time.
    /// </summary>
    /// <param name="days">The house's value, one of the choices</param>
    /// <param name="chosen">Whether the owner of the house chose it; one nobody chose never shortens</param>
    /// <param name="linkId">The link that answered</param>
    /// <param name="taken">Whether the settings of that house are taken over; before that it never shortens</param>
    /// <param name="nowUtc">Now</param>
    internal ConversationRetentionState Follow(int days, bool chosen, Guid linkId, bool taken, DateTime nowUtc)
    {
        if (days < Days && (!chosen || !taken))
        {
            return WithoutWaiting();
        }

        if (days >= Days)
        {
            return new ConversationRetentionState(days, LinkId: taken ? linkId : LinkId);
        }

        if (LinkId == linkId)
        {
            return new ConversationRetentionState(days, LinkId: linkId);
        }

        return PendingDays == days && PendingLinkId == linkId
            ? this
            : this with { PendingDays = days, PendingFromUtc = nowUtc + ShorteningDelay, PendingLinkId = linkId };
    }
}
