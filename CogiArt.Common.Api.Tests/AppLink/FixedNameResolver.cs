// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using CogiArt.Common.Api.AppLink.Linked;

namespace CogiArt.Common.Api.Tests.AppLink;

/// <summary>Every host name leads to the one address set here.</summary>
internal sealed class FixedNameResolver : AppLinkNameResolver
{
    internal IPAddress Address { get; set; } = IPAddress.Loopback;

    /// <summary>A second answer of the same name, when set.</summary>
    internal IPAddress? Other { get; set; }

    internal override Task<IPAddress[]> ResolveAsync(string host, CancellationToken cancellationToken) =>
        Task.FromResult(Other is null ? [Address] : new[] { Address, Other });
}
