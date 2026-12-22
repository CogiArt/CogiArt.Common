// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink.Wire;

namespace CogiArt.Common.Api.AppLink.Source;

/// <summary>A successful exchange: the answer and the new link for the app's event.</summary>
public sealed record AppLinkExchangeOutcome(AppLinkExchangeResponse Response, Guid LinkId, string AppName);
