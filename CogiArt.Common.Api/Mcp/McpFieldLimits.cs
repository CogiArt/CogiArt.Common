// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Mcp;

/// <summary>
/// The column lengths of an MCP access token: the label shown to the owner, the lower-case hex SHA-256 of the token string, the last
/// characters shown in the list, and the app-defined scope; plus the largest body of a token-management request.
/// </summary>
public static class McpFieldLimits
{
    public const int LabelLength = 60;
    public const int TokenHashLength = 64;
    public const int DisplaySuffixLength = 4;
    public const int ScopeLength = 50;
    public const int IssuedForLength = 50;
    public const int MaxManagementBodyBytes = 4 * 1024;
}
