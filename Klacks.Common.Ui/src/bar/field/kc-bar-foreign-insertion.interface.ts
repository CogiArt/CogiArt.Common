// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The foreign text a divert cancelled and the words around it, with the origins the field held for those words at that moment.
 * @param before - The words before the insertion point
 * @param inserted - The foreign text that was cancelled
 * @param after - The words after the insertion point; they stay in the field
 * @param beforeRuns - The origin runs of `before`; their texts concatenate exactly to `before`
 * @param afterRuns - The origin runs of `after`; their texts concatenate exactly to `after`
 */
import { KcBarRun } from '../provenance/kc-bar-run.interface';

export interface KcBarForeignInsertion {
  before: string;
  inserted: string;
  after: string;
  beforeRuns: readonly KcBarRun[];
  afterRuns: readonly KcBarRun[];
}
