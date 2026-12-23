// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.Sections;

/// <summary>The answer of an app that is not the linked side: nothing is shared with it.</summary>
public sealed class NoAppLinkSharedContent : IAppLinkSharedContent
{
    public Task<byte[]?> ReadAsync(string section, CancellationToken cancellationToken) => Task.FromResult<byte[]?>(null);
}
