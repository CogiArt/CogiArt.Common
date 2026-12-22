// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { LlmProvider } from './llm-provider.interface';

/**
 * A provider as GET /api/llm/providers lists it. An older API does not send apiVersion, priority and keyUnreadable yet, so they
 * may be missing (isShared is only sent by an app with the linked side of AppLink); normalizeProvider fills them in.
 */
export type LlmProviderWire = Omit<LlmProvider, 'apiVersion' | 'priority' | 'keyUnreadable' | 'isShared'> &
  Partial<Pick<LlmProvider, 'apiVersion' | 'priority' | 'keyUnreadable' | 'isShared'>>;
