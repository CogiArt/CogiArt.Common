// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.OwnerNotices;

/// <summary>An open notice.</summary>
/// <param name="Id">Marks it as seen</param>
/// <param name="Kind">The name of the <see cref="Core.Notices.OwnerSecurityNoticeKind"/>; a number when this version does not know it</param>
/// <param name="Name">What the app or service calls itself: shown in quotation marks and never as a link</param>
/// <param name="OccurredUtc">When it happened</param>
public sealed record OwnerNoticeSummary(Guid Id, string Kind, string Name, DateTime OccurredUtc);
