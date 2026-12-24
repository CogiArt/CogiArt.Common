// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink;

/// <summary>The one line the house's offer writes and the app reads; every other line of the pipe is skipped.</summary>
public static class AppLinkPairingCodeLine
{
    public const string Mark = "cogiart-pairing-code:";
    private const int MaxLineLength = 8 * 1024;

    public static string Write(string code) => Mark + code;

    /// <returns>The code; null when the input held none or more than one</returns>
    public static async Task<string?> ReadAsync(TextReader input, CancellationToken cancellationToken)
    {
        string? found = null;
        var marked = 0;
        while (await input.ReadLineAsync(cancellationToken) is { } line)
        {
            if (line.StartsWith(Mark, StringComparison.Ordinal))
            {
                marked++;
                found = line.Length > MaxLineLength ? null : line[Mark.Length..].Trim();
            }
        }

        return marked == 1 ? found : null;
    }
}
