// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Llm;

/// <summary>
/// The tables of the LLM area and the filter of the one-default index, with the names the Klacks apps already use.
/// </summary>
public static class LlmTables
{
    public const string ProviderSetting = "llm_provider_setting";
    public const string ModelSetting = "llm_model_setting";
    public const string ModelSyncLog = "llm_model_sync_log";
    public const string TaskModel = "llm_task_model";
    public const string DailyUsage = "llm_daily_usage";
    public const string ModelTestResultsColumn = "model_test_results";
    public const string SingleDefaultFilter = "\"is_default\" = true";
}