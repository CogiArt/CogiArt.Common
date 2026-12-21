// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;

namespace CogiArt.Common.Api.Llm.Sync;

/// <summary>
/// What one model update changed at one provider. Names are the cleaned names the update stored.
/// </summary>
public class LlmModelSyncLog
{
    public Guid Id { get; set; }

    [MaxLength(LlmFieldLimits.ProviderIdLength)]
    public string ProviderId { get; set; } = string.Empty;

    [MaxLength(LlmFieldLimits.NameLength)]
    public string ProviderName { get; set; } = string.Empty;

    public DateTime SyncedUtc { get; set; }

    public int NewModelsCount { get; set; }

    public int FailedModelsCount { get; set; }

    public int DeactivatedModelsCount { get; set; }

    public List<string> NewModelNames { get; set; } = [];

    public List<string> FailedModelNames { get; set; } = [];

    public List<string> DeactivatedModelNames { get; set; } = [];

    public List<LlmModelSyncTestResult> ModelTestResults { get; set; } = [];
}