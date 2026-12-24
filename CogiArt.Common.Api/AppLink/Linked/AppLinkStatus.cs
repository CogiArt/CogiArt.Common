// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.Linked;

/// <summary>The link as the owner sees it on the AI page.</summary>
public sealed record AppLinkStatus(
    AppLinkLinkState State,
    string? SourceName,
    string? SourceAddress,
    DateTime? LastCheckUtc,
    DateTime? LastSuccessUtc,
    AppLinkProblem Problem,
    AppLinkNotes? Notes,
    IReadOnlyList<string>? MissingSections = null,
    string? ProfileName = null,
    string? PictureVersion = null,
    IReadOnlyList<AppLinkRestingProvider>? Resting = null);
