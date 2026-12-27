// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AboutMe;

/// <summary>The fields an app asks for; the source hands out only those it lists for the app.</summary>
/// <param name="Fields">The fields</param>
public sealed record AboutMeWanted(IReadOnlyList<AboutMeField> Fields);
