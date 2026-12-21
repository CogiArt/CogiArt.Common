// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Optional hooks of the app around the language-model settings (KC_LLM_HOOKS).
 * @param afterAiStep - Runs once after the owner finished a step that makes a model usable (a provider key saved and its
 * models fetched), e.g. to offer the app's next setup step
 */
export interface KcLlmHooks {
  afterAiStep(): void;
}
