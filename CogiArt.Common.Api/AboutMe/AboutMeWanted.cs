// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AboutMe;

/// <summary>The fields an app asks for. The house does not enforce this; it is the app's own restraint.</summary>
/// <param name="Fields">The fields</param>
public sealed record AboutMeWanted(IReadOnlyList<AboutMeField> Fields);
