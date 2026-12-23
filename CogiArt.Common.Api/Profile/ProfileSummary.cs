// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Profile;

/// <summary>The stored profile without the picture itself.</summary>
/// <param name="Name">Empty while none is stored</param>
/// <param name="HasPicture">Whether <c>GET api/profile/picture</c> answers one</param>
public sealed record ProfileSummary(string Name, bool HasPicture);
