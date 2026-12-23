// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.Linked;

/// <summary>
/// What the status says about the held profile, remembered by the tag of its content, so that asking for the status does not load
/// the picture each time.
/// </summary>
public sealed class AppLinkProfileCache
{
    private volatile AppLinkProfileSummary? _summary;

    public AppLinkProfileSummary? Find(string? tag) => _summary is { } summary && summary.Tag == tag ? summary : null;

    public void Remember(AppLinkProfileSummary summary) => _summary = summary;
}
