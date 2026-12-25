// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * A table of an answer. Every row has at least one cell per header cell, a row with surplus cells has more; a cell is its runs, an empty cell has none.
 * @param aligns - The alignment of each column, as the delimiter row says
 * @param header - The cells of the header row
 * @param rows - The cells of each body row
 */
import { KcMarkdownColumnAlign } from './kc-markdown-column-align.type';
import { KcMarkdownRun } from './kc-markdown-run.interface';

export interface KcMarkdownTable {
  readonly aligns: readonly KcMarkdownColumnAlign[];
  readonly header: readonly (readonly KcMarkdownRun[])[];
  readonly rows: readonly (readonly (readonly KcMarkdownRun[])[])[];
}
