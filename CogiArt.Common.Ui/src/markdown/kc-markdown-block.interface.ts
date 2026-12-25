// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * One block of an answer: a paragraph, a heading (shown as a bold line), a bulleted or numbered list, a rule, a code block or a table.
 * @param kind - What the block is
 * @param items - The runs of each item of a list; every other block has exactly one item (that of a rule is the line as
 *   written); a table has none
 * @param start - The number of the first item of a numbered list; 1 for every other block
 * @param markers - The marker each item shows in place of a bullet: the number as written, with its . or ), in a numbered list; in a
 *   bulleted list the - or * of an item with a number in it, empty for an item with a bullet; missing when every item has a bullet
 * @param language - The text after the opening fence of a code block, if there is any
 * @param table - The cells of a table; only a table block has it
 */
import { KcMarkdownBlockKind } from './kc-markdown-block-kind.type';
import { KcMarkdownRun } from './kc-markdown-run.interface';
import { KcMarkdownTable } from './kc-markdown-table.interface';

export interface KcMarkdownBlock {
  readonly kind: KcMarkdownBlockKind;
  readonly items: readonly (readonly KcMarkdownRun[])[];
  readonly start: number;
  readonly markers?: readonly string[];
  readonly language?: string;
  readonly table?: KcMarkdownTable;
}
