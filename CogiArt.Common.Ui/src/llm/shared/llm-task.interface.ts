// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * One task the app declared, as GET /api/llm/tasks lists it. modelId is the model stored for the task (null: the task uses the
 * default model), also when that model cannot be used right now; effectiveModelId and effectiveModelName name the model that
 * answers today (null when no usable model exists). fastModelRecommended is true for a task that waits on the answer (speech
 * correction). fallbackToDefault is false for a task that runs without a model rather than with the default one (always for the
 * speech correction). labelKey is the app's i18n key of the task's name. keyUnreadableProviderId names the provider whose stored
 * key the API can no longer read when that is why the task does not run on its own model (the default answers instead, or none) or
 * on the default it falls back to (then no model answers); null or missing (older API) when no unreadable key is the cause.
 */
export interface LlmTask {
  readonly taskKey: string;
  readonly labelKey: string;
  readonly modelId: string | null;
  readonly effectiveModelId: string | null;
  readonly effectiveModelName: string | null;
  readonly fastModelRecommended: boolean;
  readonly fallbackToDefault: boolean;
  readonly keyUnreadableProviderId?: string | null;
}
