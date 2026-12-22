// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink;

/// <summary>All providers of the source and the id of its default model.</summary>
public sealed class SharedAiProviderSet
{
    public IReadOnlyList<SharedAiProvider> Providers { get; init; } = [];

    public string? DefaultModelId { get; init; }
}
