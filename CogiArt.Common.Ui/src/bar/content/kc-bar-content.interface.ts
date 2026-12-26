// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import type { KcBarButton } from './kc-bar-button.interface';
import type { KcBarFieldHints } from './kc-bar-field-hints.interface';
import type { KcBarItem } from './kc-bar-item.interface';
import type { KcBarReplacement } from './kc-bar-replacement.interface';
import type { KcBarStatus } from './kc-bar-status.interface';

export type { KcBarButton } from './kc-bar-button.interface';
export type { KcBarCommand } from './kc-bar-command.interface';
export type { KcBarFieldHints } from './kc-bar-field-hints.interface';
export type { KcBarItem } from './kc-bar-item.interface';
export type { KcBarReplacement } from './kc-bar-replacement.interface';
export type { KcBarStatus } from './kc-bar-status.interface';
export type { KcBarPlace } from './kc-bar-button.interface';

/**
 * What an app shows in kc-bar beside its field, as plain data: no templates and no framework types, so it can be handed over
 * from anywhere. Every text is already in the language of the page; the bar draws it as text, never as markup. The app hands in
 * a new object when something or the language changes. An id is only for what a test or the focus looks for.
 */
export interface KcBarContent {
  readonly buttons?: readonly KcBarButton[];
  readonly status?: readonly KcBarStatus[];
  readonly items?: readonly KcBarItem[];
  /** line: one row each, for a bar one row high; stack (default): the whole text with a worded remove button; below: small
   * tags under the row, for files. */
  readonly itemsLayout?: 'line' | 'stack' | 'below';
  /** Names the list under the row. */
  readonly itemsLabel?: string;
  /** The items take the room of the field. */
  readonly itemsWide?: boolean;
  /** The id of the list, for the field's aria-describedby. */
  readonly itemsId?: string;
  /** Says how many further rows the line layout hides. */
  readonly itemsMore?: string;
  readonly field?: KcBarFieldHints;
  readonly replace?: KcBarReplacement | null;
}
