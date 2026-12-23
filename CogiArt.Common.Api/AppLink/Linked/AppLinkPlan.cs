// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Llm.Settings;

namespace CogiArt.Common.Api.AppLink.Linked;

/// <summary>The outcome of planning a copy: the rows to add and what happens; changes to stored rows are made on them directly.</summary>
public sealed class AppLinkPlan
{
    public List<LlmProviderSetting> NewProviders { get; } = [];

    public List<LlmModelSetting> NewModels { get; } = [];

    public AppLinkNotes Notes { get; } = new();

    /// <summary>The model that becomes the default with this copy; null when the default stays.</summary>
    public LlmModelSetting? NewDefault { get; set; }
}
