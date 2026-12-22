// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.Wire;

/// <summary>
/// The content of the AI providers section: the providers that travel, the source's default model and the names of the providers that
/// stay at the source.
/// </summary>
public sealed class AppLinkAiContent
{
    public IReadOnlyList<SharedAiProvider> Providers { get; init; } = [];

    public string? DefaultModelId { get; init; }

    public IReadOnlyList<string> OnlyAtSource { get; init; } = [];
}
