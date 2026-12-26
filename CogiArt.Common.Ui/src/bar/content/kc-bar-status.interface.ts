// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export interface KcBarStatus {
  readonly key: string;
  readonly id?: string;
  readonly kind: 'busy' | 'hint' | 'error';
  /** row: its own short text in the row; line: stacked beside the field, one truncated line each; below: under the row. */
  readonly place: 'row' | 'line' | 'below';
  readonly text: string;
  /** The long form of a shortened text, for screen readers. */
  readonly detail?: string;
  readonly title?: string;
  /** True: shown, not announced. An error is announced at once, everything else politely. */
  readonly quiet?: boolean;
  /** In a narrow bar a row text wraps instead of being cut. */
  readonly wraps?: boolean;
}
