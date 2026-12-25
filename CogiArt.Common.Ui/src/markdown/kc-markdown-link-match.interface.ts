// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * A link or image found in an answer: its text and its address, both shown as plain text only.
 * @param label - The text between the square brackets
 * @param address - The text between the round brackets
 * @param end - The index right after the closing round bracket of the address
 */
export interface KcMarkdownLinkMatch {
  readonly label: string;
  readonly address: string;
  readonly end: number;
}
