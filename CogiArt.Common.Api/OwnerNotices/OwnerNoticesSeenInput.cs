// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;

namespace CogiArt.Common.Api.OwnerNotices;

/// <summary>The notices the owner has seen: exactly those the page showed, so one that arrived meanwhile stays open.</summary>
public sealed class OwnerNoticesSeenInput
{
    private const int MaxIds = 100;

    [Required]
    [MaxLength(MaxIds)]
    public List<Guid>? Ids { get; set; }
}
