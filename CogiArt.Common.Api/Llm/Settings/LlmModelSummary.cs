// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Llm.Settings;

/// <summary>
/// A stored model as the owner sees it.
/// </summary>
public sealed record LlmModelSummary(
    string ModelId,
    string ModelName,
    string ApiModelId,
    string ProviderId,
    bool IsEnabled,
    bool IsDefault)
{
    /// <summary>The database id: what a window step is about, whatever characters the app's id of the model has.</summary>
    public Guid Id { get; init; }
}
