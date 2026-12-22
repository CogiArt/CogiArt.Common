// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink;

/// <summary>
/// Tells whether this app is itself linked to a source: the source side then hands out no link code (no chains), and the LLM area
/// refuses to change what is managed at the source.
/// </summary>
public interface IAppLinkUpstreamState
{
    /// <summary>True from the connect on, also while the owner has not yet confirmed the preview.</summary>
    Task<bool> IsLinkedAsync(CancellationToken cancellationToken);

    /// <summary>True once the source's providers were taken over: a new provider with a key is then entered at the source.</summary>
    Task<bool> IsManagedElsewhereAsync(CancellationToken cancellationToken);
}
