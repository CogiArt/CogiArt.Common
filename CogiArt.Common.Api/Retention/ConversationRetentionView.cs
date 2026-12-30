// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;

namespace CogiArt.Common.Api.Retention;

/// <summary>What the owner's page shows.</summary>
public sealed record ConversationRetentionView
{
    /// <summary>The days in force; null when the stored value is none of the choices.</summary>
    public int? Days { get; init; }

    /// <summary>Whether the owner chose the value in force; for linked apps, not for the page.</summary>
    [JsonIgnore]
    public bool Chosen { get; init; }

    public required IReadOnlyList<int> Choices { get; init; }

    public int? PendingDays { get; init; }

    public DateTime? PendingFromUtc { get; init; }

    /// <summary>A change takes password and code in the request itself; elsewhere the page asks first on its own.</summary>
    public bool ProofPerChange { get; init; }
}
