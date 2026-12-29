// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink.Linked;
using CogiArt.Common.Api.AppLink.Wire;

namespace CogiArt.Common.Api.Retention;

/// <summary>A house's answer as the rule sees it.</summary>
/// <param name="Kind">What came back</param>
/// <param name="Days">The value, one of the choices; only with <see cref="ConversationRetentionAnswerKind.Value"/></param>
/// <param name="Chosen">Whether the owner of the house chose it</param>
/// <param name="Taken">Whether the settings of that house are taken over; false while the link is in preview</param>
internal sealed record ConversationRetentionAnswer(
    ConversationRetentionAnswerKind Kind, int Days = 0, bool Chosen = false, bool Taken = false)
{
    internal static readonly ConversationRetentionAnswer NoHouse = new(ConversationRetentionAnswerKind.NoHouse);

    internal static readonly ConversationRetentionAnswer Silent = new(ConversationRetentionAnswerKind.Silent);

    /// <summary>Only a sealed answer or a bare "no such route" says anything; everything else is silence.</summary>
    internal static ConversationRetentionAnswer Read(AppLinkSectionFetchResult fetched, bool taken)
    {
        if (fetched.NotKnown || fetched.Answer?.State is AppLinkAnswerStates.Revoked or AppLinkAnswerStates.NotGranted
            or AppLinkAnswerStates.NotOffered)
        {
            return NoHouse;
        }

        return fetched.Answer is { State: AppLinkAnswerStates.Content, Content: { } content }
            && ConversationRetentionContent.Read(content) is { } read
                ? new ConversationRetentionAnswer(ConversationRetentionAnswerKind.Value, read.Days, read.Chosen, taken)
                : Silent;
    }
}
