// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.Linked;

/// <summary>The grant of an exchange, or why there is none (<see cref="Problem"/>).</summary>
public sealed record AppLinkExchangeResult(AppLinkGrant? Grant, AppLinkProblem Problem, bool ReturnOriginDiffers = false);
