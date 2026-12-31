// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Llm;

/// <summary>
/// The routes of the LLM area, the same the app's web UI already calls, plus the two task routes.
/// </summary>
public static class LlmRoutes
{
    public const string Providers = "api/llm/providers";
    public const string Provider = Providers + "/{providerId}";
    public const string DiscoverProviders = Providers + "/discover";
    public const string ProviderModelSync = Provider + "/models/sync";
    public const string Administration = "api/llm/administration";
    public const string Models = "api/llm/models";
    public const string Model = Models + "/{modelId}";
    public const string ModelEnabled = Model + "/enabled";
    public const string ModelDefault = Model + "/default";
    public const string ModelSync = Models + "/sync";
    public const string ModelSyncLog = Models + "/sync-log";
    public const string Tasks = "api/llm/tasks";
    public const string Task = Tasks + "/{taskKey}";
    public const string UsageToday = "api/llm/usage/today";
    public const string LimitQueryKey = "limit";
}
