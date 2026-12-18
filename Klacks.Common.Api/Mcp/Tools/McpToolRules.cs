// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using System.Text.RegularExpressions;
using ModelContextProtocol.Server;

namespace Klacks.Common.Api.Mcp.Tools;

/// <summary>
/// The rules every tool must meet before the host starts: app tools have distinct well-formed names, a description, an object schema and
/// hints that are not read-only and destructive at once; tools registered directly with the SDK state their read-only and destructive
/// annotations.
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
