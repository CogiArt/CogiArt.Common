// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.Wire;

/// <summary>The plain answer of a section fetch: its state and, for <see cref="AppLinkAnswerStates.Content"/>, the content.</summary>
public sealed class AppLinkSectionAnswer
{
    public string State { get; init; } = string.Empty;

    public string? ContentTag { get; init; }

    public AppLinkAiContent? Content { get; init; }
}
