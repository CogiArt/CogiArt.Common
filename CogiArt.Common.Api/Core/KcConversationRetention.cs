// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Core;

/// <summary>
/// How long a stored conversation lives: it is deleted this many days after its last message. One rule for every app, not a
/// setting; the pages get the number from their server.
/// </summary>
public static class KcConversationRetention
{
    public const int Days = 92;

    /// <summary>The newest last message a conversation can have and be gone at <paramref name="nowUtc"/>.</summary>
    public static DateTime ExpiredAtOrBefore(DateTime nowUtc) => nowUtc.AddDays(-Days);
}
