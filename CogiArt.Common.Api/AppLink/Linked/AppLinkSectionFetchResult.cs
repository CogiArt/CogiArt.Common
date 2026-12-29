// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink.Wire;

namespace CogiArt.Common.Api.AppLink.Linked;

/// <summary>
/// One fetch of a shared section: the opened answer, or what the source said instead. With neither, nothing is known and the copy
/// stays.
/// </summary>
/// <param name="Answer">The sealed answer, opened</param>
/// <param name="Unreachable">The source could not be reached, so nothing more is asked of it now</param>
/// <param name="NotKnown">Something at the source's address answered that there is no such route, as a source from before it does</param>
public sealed record AppLinkSectionFetchResult(AppLinkSharedAnswer? Answer, bool Unreachable = false, bool NotKnown = false);
