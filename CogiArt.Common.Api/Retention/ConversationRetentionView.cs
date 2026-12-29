// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Retention;

/// <summary>What the owner's page shows.</summary>
public sealed record ConversationRetentionView
{
    /// <summary>The days in force; null when the stored value is none of the choices.</summary>
    public int? Days { get; init; }

    public required IReadOnlyList<int> Choices { get; init; }

    public int? PendingDays { get; init; }

    public DateTime? PendingFromUtc { get; init; }
}
