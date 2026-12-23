// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink.Sections;

namespace CogiArt.Common.Api.Tests.Testing;

/// <summary>The shared content of a linked app as a test sets it, by section.</summary>
internal sealed class FakeSharedContent : IAppLinkSharedContent
{
    internal Dictionary<string, byte[]> Sections { get; } = new(StringComparer.Ordinal);

    public Task<byte[]?> ReadAsync(string section, CancellationToken cancellationToken) =>
        Task.FromResult(Sections.GetValueOrDefault(section));
}
