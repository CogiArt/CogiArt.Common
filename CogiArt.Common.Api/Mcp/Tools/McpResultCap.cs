// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Mcp.Tools;

/// <summary>
/// The last net over a tool result: a text over <see cref="MaxResultChars"/> (or the app's lower <see cref="KcMcpLimits.MaxResultChars"/>) is cut (never inside a surrogate pair) and gets the fixed
/// notice <see cref="McpToolTexts.Truncated"/>; the JSON is then incomplete, so tools should page large results themselves.
/// </summary>
public static class McpResultCap
{
    public const int MaxResultChars = 60_000;

    /// <param name="text">The whole result text</param>
    public static string Cut(string text) => Cut(text, MaxResultChars);

    /// <param name="text">The whole result text</param>
    /// <param name="maxChars">The app's limit (<see cref="KcMcpLimits.MaxResultChars"/>), at most <see cref="MaxResultChars"/></param>
    public static string Cut(string text, int maxChars)
    {
        var limit = Math.Clamp(maxChars, 1, MaxResultChars);
        if (text.Length <= limit)
        {
            return text;
        }

        var length = char.IsHighSurrogate(text[limit - 1]) ? limit - 1 : limit;
        return text[..length] + McpToolTexts.Truncated;
    }
}
