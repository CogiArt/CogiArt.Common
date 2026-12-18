// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Common.Api.Mcp.Tools;

/// <summary>
/// The last net over a tool result: a text over <see cref="MaxResultChars"/> is cut (never inside a surrogate pair) and gets the fixed
/// notice <see cref="McpToolTexts.Truncated"/>; the JSON is then incomplete, so tools should page large results themselves.
/// </summary>
public static class McpResultCap
{
    public const int MaxResultChars = 60_000;

    /// <param name="text">The whole result text</param>
    public static string Cut(string text)
    {
        if (text.Length <= MaxResultChars)
        {
            return text;
        }

        var length = char.IsHighSurrogate(text[MaxResultChars - 1]) ? MaxResultChars - 1 : MaxResultChars;
        return text[..length] + McpToolTexts.Truncated;
    }
}
