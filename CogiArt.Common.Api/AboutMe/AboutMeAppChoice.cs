// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AboutMe;

/// <summary>An app the owner can name when creating a code.</summary>
/// <param name="Kind">The value the source keeps</param>
/// <param name="Name">The name shown</param>
public sealed record AboutMeAppChoice(string Kind, string Name);
