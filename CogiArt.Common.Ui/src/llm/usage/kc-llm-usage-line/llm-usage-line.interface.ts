// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { LlmUsageLinePart } from './llm-usage-line-part.interface';

/** What the usage line says; `estimated` and `failed` are null while there are none. */
export interface LlmUsageLine {
  readonly tokens: LlmUsageLinePart;
  readonly calls: LlmUsageLinePart;
  readonly estimated: LlmUsageLinePart | null;
  readonly failed: LlmUsageLinePart | null;
}
