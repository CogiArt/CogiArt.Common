// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink.Sections;

namespace CogiArt.Common.Api.Tests.AppLink;

/// <summary>The source app's profile as a test sets it.</summary>
internal sealed class FakeSharedProfile : ISharedProfileReader
{
    public string Name { get; set; } = "Alex Example";

    public byte[]? Picture { get; set; }

    public bool Broken { get; set; }

    public Task<SharedProfile> ReadAsync(CancellationToken cancellationToken) =>
        Broken ? throw new InvalidOperationException("broken") : Task.FromResult(new SharedProfile(Name, Picture));
}
