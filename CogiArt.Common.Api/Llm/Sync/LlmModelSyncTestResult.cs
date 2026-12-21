// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Llm.Sync;

/// <summary>
/// The test call of one model during a model update, stored as JSON in the sync log (the error kind as its number).
/// </summary>
public class LlmModelSyncTestResult
{
    public string ApiModelId { get; set; } = string.Empty;

    public string ModelName { get; set; } = string.Empty;

    public bool Passed { get; set; }

    public ModelTestErrorKind? ErrorKind { get; set; }

    public int DurationMs { get; set; }
}