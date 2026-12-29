// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Fixtures shared by the specs of the LLM settings: provider, model and task objects with sensible defaults.
 */
import { LlmModel } from '../llm/shared/llm-model.interface';
import { LlmProvider } from '../llm/shared/llm-provider.interface';
import { LlmTask } from '../llm/shared/llm-task.interface';

export const providerOf = (overrides: Partial<LlmProvider> = {}): LlmProvider => ({
  providerId: 'deepseek',
  providerName: 'DeepSeek',
  baseUrl: 'https://api.deepseek.com/v1/',
  apiVersion: null,
  priority: 10,
  requiresApiKey: true,
  hasApiKey: true,
  isEnabled: true,
  isShared: false,
  keyUnreadable: false,
  ...overrides,
});

export const modelOf = (overrides: Partial<LlmModel> = {}): LlmModel => ({
  modelId: 'chat',
  modelName: 'Chat',
  apiModelId: 'deepseek-chat',
  providerId: 'deepseek',
  isEnabled: true,
  isDefault: false,
  ...overrides,
  id: overrides.id ?? `id-${overrides.modelId ?? 'chat'}`,
});

export const taskOf = (overrides: Partial<LlmTask> = {}): LlmTask => ({
  taskKey: 'writing',
  labelKey: 'app.task.writing',
  modelId: null,
  effectiveModelId: 'chat',
  effectiveModelName: 'Chat',
  fastModelRecommended: false,
  fallbackToDefault: true,
  ...overrides,
});
