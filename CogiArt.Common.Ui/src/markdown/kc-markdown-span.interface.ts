// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * A part of a line in which stars are no markers: inline code, or a link or image.
 * @param end - The index right after the part
 * @param code - The text between the backticks; null for a link
 * @param link - The link or image; null for code
 */
import { KcMarkdownLinkMatch } from './kc-markdown-link-match.interface';

export interface KcMarkdownSpan {
  readonly end: number;
  readonly code: string | null;
  readonly link: KcMarkdownLinkMatch | null;
}
