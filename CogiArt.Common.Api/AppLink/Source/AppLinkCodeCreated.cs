// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.Source;

/// <summary>A new link code, the only time it leaves the server. Not a record, so nothing prints it.</summary>
public sealed class AppLinkCodeCreated
{
    public Guid Id { get; init; }

    public string Code { get; init; } = string.Empty;

    public DateTime ExpiresUtc { get; init; }
}
