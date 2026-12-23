// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink.Wire;

namespace CogiArt.Common.Api.AppLink.Linked;

/// <summary>
/// One fetch of a shared section: the opened answer, or what the source said instead. With neither, nothing is known and the copy
/// stays.
/// </summary>
/// <param name="Answer">The sealed answer, opened</param>
/// <param name="NotGranted">The link has no right to the section</param>
/// <param name="NotOffered">The source knows no such section</param>
public sealed record AppLinkSectionFetchResult(AppLinkSharedAnswer? Answer, bool NotGranted = false, bool NotOffered = false);
