// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink.Wire;

namespace CogiArt.Common.Api.AppLink.Linked;

/// <summary>The opened answer of a fetch, or why there is none (<see cref="Problem"/>).
/// <see cref="SameMachine"/> is true when the source proved that it runs on this computer.</summary>
public sealed record AppLinkFetchResult(AppLinkSectionAnswer? Answer, AppLinkProblem Problem, bool SameMachine = false);
