// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * One block of an answer: a paragraph, a heading (shown as a bold line), a bulleted or numbered list, a code block or a table.
 * @param kind - What the block is
 * @param items - The runs of each item of a list; a paragraph, a heading and a code block have exactly one item; a table has none
 * @param start - The number of the first item of a numbered list; 1 for every other block
 * @param table - The cells of a table; only a table block has it
 */
import { KcMarkdownBlockKind } from './kc-markdown-block-kind.type';
import { KcMarkdownRun } from './kc-markdown-run.interface';
import { KcMarkdownTable } from './kc-markdown-table.interface';

export interface KcMarkdownBlock {
  readonly kind: KcMarkdownBlockKind;
  readonly items: readonly (readonly KcMarkdownRun[])[];
  readonly start: number;
  readonly table?: KcMarkdownTable;
}
