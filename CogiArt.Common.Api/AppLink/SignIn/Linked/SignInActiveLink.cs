// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.SignIn.Linked;

/// <summary>The link as usable now, with its secrets opened; not a record, so nothing prints them.</summary>
public sealed class SignInActiveLink
{
    public required Guid LinkId { get; init; }

    /// <summary>The name the source gave itself.</summary>
    public string Name { get; init; } = string.Empty;

    public required string Address { get; init; }

    public required string Token { get; init; }

    public required byte[] Key { get; init; }

    /// <summary>True when root attested this very link as one to a source on the same server.</summary>
    public bool SameServer { get; init; }
}
