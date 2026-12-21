// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Llm.Tasks;

/// <summary>
/// The model the owner chose for one task. No row means the task uses the default model.
/// </summary>
public class LlmTaskModel
{
    public string TaskKey { get; set; } = string.Empty;

    public Guid ModelSettingId { get; set; }

    public DateTime UpdatedUtc { get; set; }
}