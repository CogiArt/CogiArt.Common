// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Tells whether a model is a reasoning model that answers slowly, by its id at the provider (SLOW_MODEL_PATTERNS); a hint only.
 * @param apiModelId - The provider's id of the model
 */
import { SLOW_MODEL_PATTERNS } from './slow-model-patterns.constants';

export function isSlowModel(apiModelId: string): boolean {
  return SLOW_MODEL_PATTERNS.some((pattern) => pattern.test(apiModelId));
}
