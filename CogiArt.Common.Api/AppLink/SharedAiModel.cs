// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink;

/// <summary>A model of a shared provider.</summary>
public sealed class SharedAiModel
{
    public string ModelId { get; init; } = string.Empty;

    public string ModelName { get; init; } = string.Empty;

    public string ApiModelId { get; init; } = string.Empty;

    public bool IsEnabled { get; init; }
}
