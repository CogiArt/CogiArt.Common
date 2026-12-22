// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.Linked;

/// <summary>What a successful exchange gives the linked app. Not a record, so nothing prints token or key.</summary>
public sealed class AppLinkGrant
{
    public Guid LinkId { get; init; }

    public string Token { get; init; } = string.Empty;

    public byte[] LinkKey { get; init; } = [];

    public string SourceName { get; init; } = string.Empty;
}
