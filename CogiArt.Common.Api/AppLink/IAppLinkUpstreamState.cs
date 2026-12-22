// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink;

/// <summary>
/// Tells the source side whether this app is itself linked to another source; then it hands out no link code (no chains).
/// </summary>
public interface IAppLinkUpstreamState
{
    Task<bool> IsLinkedAsync(CancellationToken cancellationToken);
}
