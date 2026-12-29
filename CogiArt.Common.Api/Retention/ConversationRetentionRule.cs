// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;

namespace CogiArt.Common.Api.Retention;

/// <summary>
/// By how many days a deletion run of a following app may delete. It never goes below the kept value unless the house confirmed
/// exactly that shorter value in this very run.
/// </summary>
internal static class ConversationRetentionRule
{
    internal static readonly TimeSpan LinkedBeforeShortening = TimeSpan.FromHours(24);

    /// <param name="kept">The last valid value; null when the kept row cannot be read and none is held</param>
    /// <param name="answer">What the house said in this run</param>
    /// <param name="linkedSinceUtc">Since when the present link answers; null when not known</param>
    /// <param name="nowUtc">Now</param>
    /// <returns>Null: delete nothing</returns>
    internal static int? DaysForRun(int? kept, ConversationRetentionAnswer answer, DateTime? linkedSinceUtc, DateTime nowUtc)
    {
        var longest = KcConversationRetention.Choices.Max();
        if (answer.Kind == ConversationRetentionAnswerKind.Silent)
        {
            // The owner may have lengthened just before the house went away.
            return longest;
        }

        if (answer.Kind == ConversationRetentionAnswerKind.NoHouse)
        {
            return kept is { } own ? Math.Max(own, KcConversationRetention.DefaultDays) : null;
        }

        var linked = linkedSinceUtc + LinkedBeforeShortening <= nowUtc;
        var confirmed = answer.Chosen && answer.Taken;
        if (kept is not { } current)
        {
            return confirmed && (linked || answer.Days == longest) ? answer.Days : null;
        }

        if (!confirmed)
        {
            return Math.Max(current, answer.Days);
        }

        return answer.Days >= current || linked ? answer.Days : current;
    }
}
