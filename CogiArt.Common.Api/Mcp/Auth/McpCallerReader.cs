// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Security.Claims;
using CogiArt.Common.Api.Mcp.Tokens;

namespace CogiArt.Common.Api.Mcp.Auth;

/// <summary>
/// Builds the principal of a signed-in MCP token and reads it back. Reading accepts only a principal of the scheme
/// <see cref="KcMcpAuthentication.SchemeName"/> with a token id and an owner id; anything else gives null and the caller refuses.
/// </summary>
public static class McpCallerReader
{
    /// <param name="token">The active token the request signed in with</param>
    internal static ClaimsPrincipal Create(McpAccessToken token)
    {
        List<Claim> claims =
        [
            new(McpClaimTypes.TokenId, token.Id.ToString(McpClaimTypes.TokenIdFormat, CultureInfo.InvariantCulture)),
            new(McpClaimTypes.OwnerId, token.OwnerId.ToString(CultureInfo.InvariantCulture)),
        ];
        if (token.Scope is not null)
        {
            claims.Add(new Claim(McpClaimTypes.Scope, token.Scope));
        }

        return new ClaimsPrincipal(new ClaimsIdentity(claims, KcMcpAuthentication.SchemeName));
    }

    /// <param name="user">The principal of the request</param>
    public static McpCaller? Read(ClaimsPrincipal? user)
    {
        if (user?.Identities.FirstOrDefault(identity =>
                identity is { IsAuthenticated: true, AuthenticationType: KcMcpAuthentication.SchemeName }) is not { } identity
            || !Guid.TryParseExact(identity.FindFirst(McpClaimTypes.TokenId)?.Value, McpClaimTypes.TokenIdFormat, out var tokenId)
            || !int.TryParse(identity.FindFirst(McpClaimTypes.OwnerId)?.Value, NumberStyles.None, CultureInfo.InvariantCulture, out var ownerId))
        {
            return null;
        }

        return new McpCaller(tokenId, ownerId, identity.FindFirst(McpClaimTypes.Scope)?.Value);
    }
}
