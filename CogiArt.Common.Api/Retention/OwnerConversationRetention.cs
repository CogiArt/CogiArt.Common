// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Retention;

/// <summary>The one row of <c>owner_conversation_retention</c> in the house.</summary>
public sealed class OwnerConversationRetention
{
    public const int RowId = 1;

    public int Id { get; set; } = RowId;

    /// <summary>Null while the owner chose nothing: the default counts.</summary>
    public int? Days { get; set; }

    public int? PendingDays { get; set; }

    public DateTime? PendingFromUtc { get; set; }
}
