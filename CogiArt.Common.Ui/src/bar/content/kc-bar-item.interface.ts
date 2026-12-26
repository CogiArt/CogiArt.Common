// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/** A closed block or file that goes along with the text. */
export interface KcBarItem {
  readonly key: string;
  readonly kind: 'file' | 'pasted' | 'speech';
  readonly text: string;
  /** Names the kind where it is marked, for a pasted block its mark. */
  readonly label?: string;
  /** A short addition, for a file its size (shown under the row only). */
  readonly note?: string;
  readonly remove?: { readonly label: string; readonly text: string; readonly disabled?: boolean };
}
