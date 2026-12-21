// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Nodes;

namespace CogiArt.Common.Api.Mcp.Tools;

/// <summary>
/// The fixed frame around every successful tool result, because it carries stored text that did not come from the calling tool:
/// <c>{"untrustedExternalContent": true, "notice": ..., "data": ...}</c>, in that order, so a cut at the length limit only shortens the data.
/// </summary>
public static class McpUntrustedFrame
{
    public const string FlagKey = "untrustedExternalContent";
    public const string NoticeKey = "notice";
    public const string DataKey = "data";

    /// <param name="data">The result data</param>
    public static JsonObject Wrap(JsonNode? data) => Wrap(data, McpToolTexts.UntrustedContentNotice);

    /// <param name="data">The result data</param>
    /// <param name="notice">The app's notice (<see cref="KcMcpOptions.UntrustedContentNotice"/>)</param>
    public static JsonObject Wrap(JsonNode? data, string notice) => new()
    {
        [FlagKey] = true,
        [NoticeKey] = notice,
        [DataKey] = data,
    };
}
