// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink.Wire;

namespace CogiArt.Common.Api.AppLink.Source;

/// <summary>
/// A successful exchange: the answer and the new link for the app's event. Without a <see cref="Response"/> the code and its proof were
/// right, but the app's return origin is not the one the code was offered for: nothing was changed.
/// </summary>
public sealed record AppLinkExchangeOutcome(AppLinkExchangeResponse? Response, Guid LinkId, string AppName);
