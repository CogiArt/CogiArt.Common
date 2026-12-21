// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core.Text;

namespace CogiArt.Common.Api.McpClient.Remote;

/// <summary>
/// The one cleaning of what a server says about itself, used when it is stored and when it is compared at call time, so both sides
/// always compare the same text.
/// </summary>
public static class McpClientServerIdentity
{
    /// <param name="name">The server name from initialize, or null</param>
    /// <returns>The cleaned name, or null when the server sent none (an empty name counts as none)</returns>
    public static string? Name(string? name) =>
        string.IsNullOrWhiteSpace(name) ? null : TextSanitizer.CleanName(name, McpClientFieldLimits.ServerNameLength) is { Length: > 0 } clean ? clean : null;

    /// <param name="version">The server version from initialize, or null</param>
    public static string? Version(string? version) => version is null ? null : TextSanitizer.CleanName(version, McpClientFieldLimits.ServerVersionLength);
}
