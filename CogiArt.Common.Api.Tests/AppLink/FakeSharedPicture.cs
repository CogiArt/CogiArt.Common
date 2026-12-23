// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink;

namespace CogiArt.Common.Api.Tests.AppLink;

/// <summary>The source app's profile picture as a test sets it.</summary>
internal sealed class FakeSharedPicture : ISharedProfilePictureReader
{
    public byte[]? Picture { get; set; }

    public Task<byte[]?> ReadAsync(CancellationToken cancellationToken) => Task.FromResult(Picture);
}
