// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.Linked;

/// <summary>How a connect ended; <paramref name="LinkId"/> is the link it wrote, when it wrote one.</summary>
internal sealed record AppLinkConnectResult(AppLinkOutcome Outcome, Guid LinkId = default, bool ReturnOriginDiffers = false);
