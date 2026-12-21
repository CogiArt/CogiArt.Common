// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Atrium;

/// <summary>
/// One notice for the app to show: the kind and a short English detail the app may translate by kind.
/// </summary>
/// <param name="Kind">What the notice is about.</param>
/// <param name="Detail">Short factual text, for logs and as a fallback.</param>
public sealed record AtriumNotice(AtriumNoticeKind Kind, string Detail);
