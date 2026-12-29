// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Retention;

/// <summary>What a following app got when it asked its house.</summary>
internal enum ConversationRetentionAnswerKind
{
    /// <summary>One of the choices.</summary>
    Value,

    /// <summary>There is no house to speak of: no link, or one the house ended, gives nothing to, or does not know.</summary>
    NoHouse,

    /// <summary>Nothing usable: nobody knows what the house says now.</summary>
    Silent,
}
