// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AboutMe;

/// <summary>The kinds an app asks for; the source hands out only those it lists for the app.</summary>
/// <param name="Kinds">The kinds</param>
public sealed record AboutMeWanted(IReadOnlyList<AboutMeKind> Kinds);
