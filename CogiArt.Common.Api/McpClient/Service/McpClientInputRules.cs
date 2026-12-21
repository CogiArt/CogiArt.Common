// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;
using CogiArt.Common.Api.Core.Text;

namespace CogiArt.Common.Api.McpClient.Service;

/// <summary>
/// The rules of the owner's input: a short key (lower-case letter, then up to 11 letters or digits), a label without control or format
/// characters, a token of 8 to 4096 visible ASCII characters (no spaces), whose last four characters are all the list ever shows.
/// </summary>
public static partial class McpClientInputRules
{
    public const int MinTokenLength = 16;
    private const char FirstVisible = '!';
    private const char LastVisible = '~';

    public static bool IsKeyValid(string? key) => key is not null && KeyPattern().IsMatch(key);

    /// <param name="name">The label as entered</param>
    /// <returns>The label to store, or null when it breaks the rule</returns>
    public static string? Name(string? name)
    {
        var trimmed = name?.Trim();
        if (string.IsNullOrEmpty(trimmed) || trimmed.Length > McpClientFieldLimits.NameLength)
        {
            return null;
        }

        return TextSanitizer.CleanName(trimmed, McpClientFieldLimits.NameLength) == trimmed ? trimmed : null;
    }

    public static bool IsTokenValid(string? token) =>
        token is { Length: >= MinTokenLength and <= McpClientFieldLimits.MaxTokenLength } && token.All(character => character is >= FirstVisible and <= LastVisible);

    public static string DisplaySuffix(string token) => token[^McpClientFieldLimits.DisplaySuffixLength..];

    [GeneratedRegex(@"^[a-z][a-z0-9]{0,11}\z", RegexOptions.CultureInvariant)]
    private static partial Regex KeyPattern();
}
