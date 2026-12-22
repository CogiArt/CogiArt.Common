// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.Linked;

/// <summary>A preview, or why there is none.</summary>
public sealed record AppLinkPreviewResult(AppLinkOutcome Outcome, AppLinkPreview? Preview);
