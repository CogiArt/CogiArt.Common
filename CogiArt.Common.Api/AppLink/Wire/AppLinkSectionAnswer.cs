// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;

namespace CogiArt.Common.Api.AppLink.Wire;

/// <summary>The plain answer of a section fetch: its state and, for <see cref="AppLinkAnswerStates.Content"/>, the content.</summary>
public sealed class AppLinkSectionAnswer
{
    public string State { get; init; } = string.Empty;

    public string? ContentTag { get; init; }

    public AppLinkAiContent? Content { get; init; }

    /// <summary>Set when the source read the linked app's same-machine file; then the content holds its loopback providers too.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? SameMachineProof { get; init; }
}
