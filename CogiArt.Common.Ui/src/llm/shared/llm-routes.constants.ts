// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The LLM routes below the app's API base (KC_API_BASE), and the routes of one provider, model or task (the id is URL-encoded as
 * one path segment).
 */
export const LlmRoutes = {
  ADMINISTRATION: '/llm/administration',
  MODELS: '/llm/models',
  MODELS_SYNC: '/llm/models/sync',
  MODELS_SYNC_LOG: '/llm/models/sync-log',
  PROVIDERS: '/llm/providers',
  PROVIDERS_DISCOVER: '/llm/providers/discover',
  TASKS: '/llm/tasks',
  USAGE_TODAY: '/llm/usage/today',
} as const;

export const LLM_SYNC_LOG_LIMIT_PARAMETER = 'limit';

const segment = (value: string): string => encodeURIComponent(value);

export const llmProviderRoute = (providerId: string): string => `${LlmRoutes.PROVIDERS}/${segment(providerId)}`;
export const llmProviderModelsSyncRoute = (providerId: string): string => `${llmProviderRoute(providerId)}/models/sync`;
export const llmModelRoute = (modelId: string): string => `${LlmRoutes.MODELS}/${segment(modelId)}`;
export const llmModelDefaultRoute = (modelId: string): string => `${llmModelRoute(modelId)}/default`;
export const llmModelEnabledRoute = (modelId: string): string => `${llmModelRoute(modelId)}/enabled`;
export const llmTaskRoute = (taskKey: string): string => `${LlmRoutes.TASKS}/${segment(taskKey)}`;
