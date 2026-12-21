// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Nodes;

namespace CogiArt.Common.Api.Mcp.Tools;

/// <summary>
/// The answer of a tool: data (wrapped by the library in the untrusted frame) or a refusal with a short code the tool defines.
/// </summary>
/// <param name="IsError">True for a refusal</param>
/// <param name="Data">The result data; for a refusal <c>{"code": ...}</c></param>
public sealed record McpToolResult(bool IsError, JsonNode? Data)
{
    public const string CodeKey = "code";

    /// <param name="data">The result data</param>
    public static McpToolResult Ok(JsonNode? data) => new(false, data);

    /// <param name="code">A short code that names the reason, never a submitted value</param>
    public static McpToolResult Refused(string code) => new(true, new JsonObject { [CodeKey] = code });
}
