// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;

namespace CogiArt.Common.Api.Retention;

/// <summary>The body of a change.</summary>
public sealed record ConversationRetentionInput
{
    [Required]
    public int? Days { get; init; }
}
