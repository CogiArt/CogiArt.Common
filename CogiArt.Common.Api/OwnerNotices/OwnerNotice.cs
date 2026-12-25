// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core.Notices;

namespace CogiArt.Common.Api.OwnerNotices;

/// <summary>Something the owner is told, in <c>owner_notice</c>, open until it was seen.</summary>
public sealed class OwnerNotice
{
    public const int NameLength = 200;

    /// <summary>The id the notice came with; the same id is stored once.</summary>
    public Guid Id { get; set; }

    public OwnerSecurityNoticeKind Kind { get; set; }

    /// <summary>The app or service it is about, as it named itself: not proven.</summary>
    public string Name { get; set; } = string.Empty;

    public DateTime OccurredUtc { get; set; }

    /// <summary>Null while the notice is open; set when the owner has seen it or a newer one took its place.</summary>
    public DateTime? SeenUtc { get; set; }
}
