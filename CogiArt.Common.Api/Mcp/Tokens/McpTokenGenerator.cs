// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core.Tokens;

namespace CogiArt.Common.Api.Mcp.Tokens;

/// <summary>
/// Generates, hashes and shape-checks MCP tokens: the app's prefix and 32 random bytes in Base64url without padding (43 characters);
/// the shared <see cref="KcTokenGenerator"/> under the MCP names.
/// </summary>
public static class McpTokenGenerator
{
    public const int RandomBytes = KcTokenGenerator.RandomBytes;

    /// <param name="prefix">The app's token prefix</param>
    public static McpGeneratedToken Generate(string prefix)
    {
        var generated = KcTokenGenerator.Generate(prefix);
        return new McpGeneratedToken(generated.PlainKey, generated.Hash, generated.DisplaySuffix);
    }

    /// <param name="plainKey">A token string</param>
    public static string Hash(string plainKey) => KcTokenGenerator.Hash(plainKey);

    /// <param name="candidate">A string that claims to be a token</param>
    /// <param name="prefix">The app's token prefix</param>
    public static bool IsWellFormed(string candidate, string prefix) => KcTokenGenerator.IsWellFormed(candidate, prefix);
}
