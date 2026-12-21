// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Atrium;

/// <summary>
/// A PostgreSQL major version that Atrium postponed because some registered apps are too old for it.
/// </summary>
/// <param name="Major">The postponed major version.</param>
/// <param name="AppsBelow">Ids of the apps below the minimum version of that major.</param>
public sealed record AtriumPendingMajor(int Major, IReadOnlyList<string> AppsBelow);
