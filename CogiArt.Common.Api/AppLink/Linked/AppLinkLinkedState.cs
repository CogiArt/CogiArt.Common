// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.Linked;

/// <summary>Tells the source side and the LLM area whether this app is linked.</summary>
/// <param name="store">The link row</param>
public sealed class AppLinkLinkedState(IAppLinkLinkedStore store) : IAppLinkUpstreamState
{
    public async Task<bool> IsLinkedAsync(CancellationToken cancellationToken) =>
        (await store.ReadAsync(cancellationToken))?.State is AppLinkLinkState.Preview or AppLinkLinkState.Active;

    public async Task<bool> IsManagedElsewhereAsync(CancellationToken cancellationToken) =>
        (await store.ReadAsync(cancellationToken))?.State == AppLinkLinkState.Active;
}
