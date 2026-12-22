// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink;

/// <summary>The default of an app without the linked side: it is never linked.</summary>
public sealed class NoAppLinkUpstream : IAppLinkUpstreamState
{
    public Task<bool> IsLinkedAsync(CancellationToken cancellationToken) => Task.FromResult(false);

    public Task<bool> IsManagedElsewhereAsync(CancellationToken cancellationToken) => Task.FromResult(false);
}
