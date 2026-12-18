// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using System.Text.RegularExpressions;
using ModelContextProtocol.Server;

namespace Klacks.Common.Api.Mcp.Tools;

/// <summary>
/// The rules every tool must meet before the host starts: app tools have distinct well-formed names, a description, an object schema and
/// hints that are not read-only and destructive at once; tools registered directly with the SDK state their read-only and destructive
/// annotations. Scopes (<see cref="HaveValidScopes"/>, <see cref="SdkToolsFitScopes"/>): when the app declares scopes, an app tool that is
/// not read-only names its allowed scopes, every named scope is declared, and an SDK tool is read-only (the SDK calls it itself, so the
/// library cannot check its scope). At call time <see cref="MayUse"/> decides, fail closed.
/// </summary>
public static partial class McpToolRules
{
    private const string ObjectType = "object";
    private const string TypeKey = "type";

    /// <param name="descriptors">The descriptors of the app's tools</param>
    public static bool AreValid(IReadOnlyList<McpToolDescriptor?> descriptors) =>
        descriptors.All(IsValid)
        && descriptors.Select(descriptor => descriptor!.Name).Distinct(StringComparer.Ordinal).Count() == descriptors.Count;

    /// <param name="tools">The tools registered with the SDK itself</param>
    public static bool HaveHints(IEnumerable<McpServerTool> tools) =>
        tools.All(tool => tool.ProtocolTool.Annotations is { ReadOnlyHint: not null, DestructiveHint: not null });

    /// <param name="descriptors">The descriptors of the app's tools</param>
    /// <param name="scopes">The scopes the app declares (<see cref="KcMcpOptions.Scopes"/>)</param>
    public static bool HaveValidScopes(IReadOnlyList<McpToolDescriptor?> descriptors, IReadOnlyList<string> scopes) =>
        descriptors.All(descriptor => descriptor is null || ScopesFit(descriptor, scopes));

    /// <param name="tools">The tools registered with the SDK itself</param>
    /// <param name="scopes">The scopes the app declares</param>
    public static bool SdkToolsFitScopes(IEnumerable<McpServerTool> tools, IReadOnlyList<string> scopes) =>
        scopes.Count == 0 || tools.All(tool => tool.ProtocolTool.Annotations?.ReadOnlyHint == true);

    /// <summary>
    /// True when a token of this scope may see and call the tool. A token scope the app does not declare (removed since, or any scope
    /// while the app declares none) gets no tool at all; a tool with allowed scopes needs a token whose scope is one of them; a tool
    /// without allowed scopes is open to every other token (including one without a scope).
    /// </summary>
    /// <param name="descriptor">The tool</param>
    /// <param name="tokenScope">The scope of the signed-in token; null when it has none</param>
    /// <param name="scopes">The scopes the app declares now</param>
    public static bool MayUse(McpToolDescriptor descriptor, string? tokenScope, IReadOnlyList<string> scopes) =>
        (tokenScope is null || scopes.Contains(tokenScope, StringComparer.Ordinal))
        && (descriptor.AllowedScopes is null || (tokenScope is not null && descriptor.AllowedScopes.Contains(tokenScope, StringComparer.Ordinal)));

    private static bool ScopesFit(McpToolDescriptor descriptor, IReadOnlyList<string> scopes) =>
        descriptor.AllowedScopes is null
            ? scopes.Count == 0 || descriptor.Hints?.ReadOnly == true
            : descriptor.AllowedScopes.Count > 0 && descriptor.AllowedScopes.All(scope => scope is not null && scopes.Contains(scope, StringComparer.Ordinal));

    private static bool IsValid(McpToolDescriptor? descriptor) =>
        descriptor is { Hints: not null }
        && descriptor.Name is not null && NamePattern().IsMatch(descriptor.Name)
        && !string.IsNullOrWhiteSpace(descriptor.Description)
        && descriptor.InputSchema.ValueKind == JsonValueKind.Object
        && descriptor.InputSchema.TryGetProperty(TypeKey, out var type) && type.ValueKind == JsonValueKind.String
        && type.GetString() == ObjectType
        && !(descriptor.Hints.ReadOnly && descriptor.Hints.Destructive);

    [GeneratedRegex(@"^[a-z][a-z0-9_]{0,63}\z", RegexOptions.CultureInvariant)]
    private static partial Regex NamePattern();
}
