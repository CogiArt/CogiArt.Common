// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Patterns of the provider's model ids (apiModelId) of reasoning models, which think before they answer and so answer slowly: the
 * o-series (also behind a gateway prefix such as "openai/o3-mini"), ids ending in "-reasoner" and ids containing "thinking". Only a
 * hint in the UI, never a block.
 */
export const SLOW_MODEL_PATTERNS: readonly RegExp[] = [/(^|\/)o\d/i, /-reasoner$/i, /thinking/i];
