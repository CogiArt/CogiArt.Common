// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Body of PUT /api/llm/tasks/{taskKey}: the model id to use for the task, or null for the default model.
 */
export interface SetLlmTaskModelRequest {
  readonly modelId: string | null;
}
