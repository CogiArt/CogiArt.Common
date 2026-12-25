// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * A block of an answer while its lines are still being read: the raw text of each item before the inline markers are read.
 * @param kind - What the block is
 * @param items - The raw text of each item; every other block has exactly one
 * @param start - The number of the first item of a numbered list; 1 for every other block
 * @param markers - The marker of each item as written (number, - or *); only a list has them
 * @param language - The text after the opening fence of a code block
 */
import { KcMarkdownBlockKind } from './kc-markdown-block-kind.type';

export interface KcMarkdownOpenBlock {
  readonly kind: KcMarkdownBlockKind;
  readonly items: string[];
  readonly start: number;
  readonly markers?: string[];
  readonly language?: string;
}
