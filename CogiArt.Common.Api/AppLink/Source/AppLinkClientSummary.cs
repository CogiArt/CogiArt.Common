// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.Source;

/// <summary>A connected app as the owner sees it.</summary>
public sealed record AppLinkClientSummary(
    Guid Id,
    string Label,
    AppLinkClientState State,
    DateTime CreatedUtc,
    DateTime? CodeExpiresUtc,
    DateTime? LastUsedUtc,
    DateTime? RevokedUtc);
