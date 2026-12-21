// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using System.Text.Json.Nodes;
using CogiArt.Common.Api.Core.Text;
using CogiArt.Common.Api.Mcp;
using ModelContextProtocol.Protocol;

namespace CogiArt.Common.Api.McpClient.Remote;

/// <summary>
/// Reads, stores and reads back the scopes a server reports for the token of a connection (its capability
/// <see cref="McpTokenScopeCapability.Key"/> = <c>{"scopes": [...]}</c>). Anything of another shape counts as not reported, never as an
/// error; entries are cleaned like names, non-strings and empty ones dropped. Stored as a JSON list cut to whole entries that fit the
/// column. Information for the owner only, never an authorisation decision.
/// </summary>
public static class McpClientTokenScopes
{
    private const int MaxScopeLength = 60;

    /// <param name="capabilities">What the server announced when the connection was opened</param>
    public static IReadOnlyList<string>? Read(ServerCapabilities? capabilities)
    {
        if (capabilities?.Experimental is not { } experimental
            || !experimental.TryGetValue(McpTokenScopeCapability.Key, out var value)
            || ToNode(value) is not JsonObject capability
            || capability[McpTokenScopeCapability.ScopesProperty] is not JsonArray scopes)
        {
            return null;
        }

        return scopes
            .Select(scope => scope is JsonValue text && text.TryGetValue<string>(out var raw) ? TextSanitizer.CleanName(raw, MaxScopeLength) : string.Empty)
            .Where(scope => scope.Length > 0)
            .ToList();
    }

    /// <param name="scopes">The reported scopes; null when none were reported</param>
    public static string? Serialize(IReadOnlyList<string>? scopes)
    {
        if (scopes is null)
        {
            return null;
        }

        var kept = new JsonArray();
        foreach (var scope in scopes)
        {
            kept.Add(scope);
            if (kept.ToJsonString().Length > McpClientFieldLimits.ScopesLength)
            {
                kept.RemoveAt(kept.Count - 1);
                break;
            }
        }

        return kept.ToJsonString();
    }

    /// <param name="stored">The column value</param>
    public static IReadOnlyList<string>? Parse(string? stored)
    {
        if (string.IsNullOrEmpty(stored))
        {
            return null;
        }

        try
        {
            return JsonNode.Parse(stored) is JsonArray list && list.All(entry => entry is JsonValue value && value.TryGetValue<string>(out _))
                ? list.Select(entry => entry!.GetValue<string>()).ToList()
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static JsonNode? ToNode(object? value) => value switch
    {
        null => null,
        JsonNode node => node,
        JsonElement element => JsonNode.Parse(element.GetRawText()),
        _ => null,
    };
}
