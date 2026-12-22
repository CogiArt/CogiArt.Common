// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink.Wire;

namespace CogiArt.Common.Api.AppLink.Source;

/// <summary>A section fetch: whether the link may read the section, and the sealed answer if one could be built.</summary>
public sealed record AppLinkSectionOutcome(bool Allowed, AppLinkSealedResponse? Response);
