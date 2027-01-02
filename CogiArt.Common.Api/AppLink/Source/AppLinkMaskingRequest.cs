// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.Source;

/// <summary>The body of allowing an app details only for replacing.</summary>
public sealed class AppLinkMaskingRequest
{
    /// <summary>The kinds the owner saw at the tick, by their keys; only exactly the current list is allowed.</summary>
    public List<string?>? Kinds { get; init; }
}
