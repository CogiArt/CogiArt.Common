// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.OwnerNotices;

/// <summary>What the owner has not seen yet.</summary>
/// <param name="Notices">The newest ones, newest first</param>
/// <param name="Further">How many older ones are open besides; they follow once these were seen</param>
/// <param name="OldestUtc">The time of the oldest open one; null without any</param>
public sealed record OwnerNoticesAnswer(IReadOnlyList<OwnerNoticeSummary> Notices, int Further, DateTime? OldestUtc);
