// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.Sections;

/// <summary>The owner's name and picture; also the content of the profile section.</summary>
/// <param name="Name">The name, empty when there is none</param>
/// <param name="Picture">The JPEG, or null when there is none</param>
public sealed record SharedProfile(string Name, byte[]? Picture);
