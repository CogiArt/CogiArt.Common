// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/** A text key of the usage line with its formatted number. */
export interface LlmUsageLinePart {
  readonly key: string;
  readonly count: string;
}
