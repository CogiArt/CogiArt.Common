// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using System.Text.Json.Nodes;
using ModelContextProtocol.Protocol;

namespace CogiArt.Common.Api.McpClient.Run;

/// <summary>
/// What a server put beside its answer under one key of <c>_meta</c>: the text behind the placeholders it wrote, placeholder by
/// placeholder. The values are untrusted text, passed on as they came: not cleaned, not cut and not logged. Its string form prints a
/// count only.
/// </summary>
public sealed class McpClientReadableNames
{
    public const string MetaKey = "cogiart.com/readable-names";

    private McpClientReadableNames(IReadOnlyDictionary<string, string> values) => Values = values;

    public IReadOnlyDictionary<string, string> Values { get; }

    public override string ToString() => $"{nameof(McpClientReadableNames)} (count = {Values.Count})";

    /// <summary>
    /// The names of an answer; null when the key is missing or holds no object. Entries that are no text are skipped. An answer whose
    /// names carry one of the owner's stored tokens gives none.
    /// </summary>
    /// <param name="answer">The answer of the server</param>
    /// <param name="tokens">The owner's stored tokens in clear text</param>
    internal static McpClientReadableNames? Read(CallToolResult answer, IReadOnlyList<string> tokens)
    {
        if (answer.Meta?[MetaKey] is not JsonObject entries || McpClientSecretScan.Carries(entries, tokens))
        {
            return null;
        }

        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (placeholder, value) in entries)
        {
            if (value is JsonValue leaf && leaf.GetValueKind() == JsonValueKind.String)
            {
                values[placeholder] = leaf.GetValue<string>();
            }
        }

        return new McpClientReadableNames(values);
    }
}
