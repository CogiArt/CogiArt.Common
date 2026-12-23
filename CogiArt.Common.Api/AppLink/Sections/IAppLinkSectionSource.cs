// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.Sections;

/// <summary>One section of shared settings the source offers, besides the AI providers. A code grants it by its name.</summary>
public interface IAppLinkSectionSource
{
    string Section { get; }

    /// <summary>The content as it travels, or null when there is nothing. A read that cannot be completed must throw.</summary>
    Task<byte[]?> ReadAsync(CancellationToken cancellationToken);
}
