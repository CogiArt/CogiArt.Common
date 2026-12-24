// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using System.Text.Json;

namespace CogiArt.Common.Api.Mcp.Tokens;

/// <summary>
/// The one line that carries an app token through a pipe from the issuing app's command to the receiving app's command: a fixed mark and
/// a JSON object with id, secret and expiry. The mark lets the reader pass over log lines an app writes to the same stream.
/// </summary>
public static class McpAppTokenLine
{
    public const string Mark = "cogiart-app-token:";
    private const int MaxLineLength = 8 * 1024;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static string Write(Guid id, string token, DateTime expiresUtc) => Mark + JsonSerializer.Serialize(new Content(id, token, expiresUtc), Json);

    /// <summary>Reads to the end and returns the one marked line; null when there is none, more than one, or a malformed one.</summary>
    /// <param name="input">The receiving end of the pipe</param>
    /// <param name="cancellationToken">Ends the read early</param>
    public static async Task<McpTokenRenewal?> ReadAsync(TextReader input, CancellationToken cancellationToken)
    {
        McpTokenRenewal? found = null;
        var marked = 0;
        while (await input.ReadLineAsync(cancellationToken) is { } line)
        {
            if (line.StartsWith(Mark, StringComparison.Ordinal))
            {
                marked++;
                found = Parse(line);
            }
        }

        return marked == 1 ? found : null;
    }

    private static McpTokenRenewal? Parse(string line)
    {
        if (line.Length > MaxLineLength)
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<Content>(line.AsSpan(Mark.Length), Json) is { Token.Length: > McpFieldLimits.DisplaySuffixLength } content
                   && content.Id != Guid.Empty && content.ExpiresUtc.Kind == DateTimeKind.Utc
                ? new McpTokenRenewal(content.Id, content.Token[^McpFieldLimits.DisplaySuffixLength..], content.ExpiresUtc, content.Token)
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private sealed record Content(Guid Id, string Token, DateTime ExpiresUtc)
    {
        private bool PrintMembers(StringBuilder builder)
        {
            builder.Append(nameof(Id)).Append(" = ").Append(Id);
            return true;
        }
    }
}
