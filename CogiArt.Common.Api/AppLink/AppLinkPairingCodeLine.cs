// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink;

/// <summary>
/// The line with the code, which the house's offer writes and the app reads; the app skips every other line of the pipe, also the one
/// that names the offer for whoever may have to take it back.
/// </summary>
public static class AppLinkPairingCodeLine
{
    public const string Mark = "cogiart-pairing-code:";
    public const string OfferMark = "cogiart-pairing-offer:";
    private const int MaxLineLength = 8 * 1024;

    public static string Write(string code) => Mark + code;

    /// <param name="id">The link of the offer; no secret</param>
    public static string WriteId(Guid id) => OfferMark + id;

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
