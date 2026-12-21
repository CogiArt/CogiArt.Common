// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using CogiArt.Common.Api.Core;
using Microsoft.AspNetCore.Http;

namespace CogiArt.Common.Api.Tests.Mcp;

/// <summary>
/// The current owner of the MCP test hosts: the owner claim of <see cref="TestOwnerAuthenticationHandler"/>, else the single owner.
/// </summary>
internal sealed class ClaimOwnerId(IHttpContextAccessor accessor) : ICurrentOwnerId
{
    public int Value =>
        int.TryParse(accessor.HttpContext?.User.FindFirst(TestOwnerAuthenticationHandler.OwnerClaim)?.Value, CultureInfo.InvariantCulture, out var owner)
            ? owner
            : SingleOwnerId.OwnerId;
}
