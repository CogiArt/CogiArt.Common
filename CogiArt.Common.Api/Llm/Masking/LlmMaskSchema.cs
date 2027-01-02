// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Frozen;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace CogiArt.Common.Api.Llm.Masking;

/// <summary>
/// Masks the texts of a tool's parameter schema: every string under description, title, enum, const, default, examples and the
/// names and comments beside them, at any depth. Names of properties and every other keyword stay, and so does a property that is only named like one of these keywords.
/// </summary>
internal static class LlmMaskSchema
{
    private static readonly FrozenSet<string> TextKeywords =
        new[] { "description", "title", "enum", "const", "default", "examples", "$comment", "enumNames", "x-enumDescriptions" }.ToFrozenSet(StringComparer.Ordinal);

    private static readonly FrozenSet<string> NamedSchemaKeywords =
        new[] { "properties", "patternProperties", "$defs", "definitions", "dependentSchemas" }.ToFrozenSet(StringComparer.Ordinal);

    /// <param name="schema">The schema of one parameter; it is never changed</param>
    /// <param name="mask">Masks one text</param>
    /// <returns>A masked copy, or the schema itself when it holds nothing to mask</returns>
    internal static object Masked(object schema, Func<string, string> mask)
    {
        var node = JsonSerializer.SerializeToNode(schema);
        var before = node?.ToJsonString();
        Walk(node, mask);
        return string.Equals(node?.ToJsonString(), before, StringComparison.Ordinal) ? schema : JsonSerializer.SerializeToElement(node);
    }

    private static void Walk(JsonNode? schema, Func<string, string> mask)
    {
        if (schema is JsonArray list)
        {
            foreach (var item in list)
            {
                Walk(item, mask);
            }
        }
        else if (schema is JsonObject keywords)
        {
            foreach (var (keyword, value) in keywords.ToList())
            {
                if (TextKeywords.Contains(keyword))
                {
                    keywords[keyword] = Texts(value, mask);
                }
                else if (NamedSchemaKeywords.Contains(keyword) && value is JsonObject named)
                {
                    foreach (var (_, inner) in named)
                    {
                        Walk(inner, mask);
                    }
                }
                else
                {
                    Walk(value, mask);
                }
            }
        }
    }

    private static JsonNode? Texts(JsonNode? value, Func<string, string> mask) => value switch
    {
        JsonObject fields => new JsonObject(fields.Select(field => KeyValuePair.Create(field.Key, Texts(field.Value, mask)))),
        JsonArray items => new JsonArray(items.Select(item => Texts(item, mask)).ToArray()),
        JsonValue leaf when leaf.GetValueKind() == JsonValueKind.String => JsonValue.Create(mask(leaf.GetValue<string>())),
        _ => value?.DeepClone(),
    };
}
