// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * What an app shows in kc-bar beside its field, as plain data: no templates and no framework types, so it can be handed over
 * from anywhere. Every text is already in the language of the page; the bar draws it as text, never as markup. The app hands in
 * a new object when something or the language changes. An id is only for what a test or the focus looks for.
 */
export type KcBarPlace = 'field' | 'trailing';

export interface KcBarButton {
  readonly key: string;
  readonly id?: string;
  /** A name of the bar's symbol table; an unknown one gets a neutral symbol. */
  readonly icon: string;
  readonly label: string;
  readonly place: KcBarPlace;
  readonly tone?: 'default' | 'attention' | 'active';
  readonly disabled?: boolean;
  readonly pressed?: boolean;
  readonly shortcut?: string;
}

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

/** Takes the place of the field: what is to be said instead, and what can be done. */
export interface KcBarReplacement {
  readonly id?: string;
  readonly textId?: string;
  readonly text: string;
  readonly title?: string;
  readonly actions?: readonly KcBarButton[];
}

export interface KcBarFieldHints {
  readonly label?: string | null;
  readonly placeholder?: string | null;
  readonly maxLength?: number;
}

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

export interface KcBarCommand {
  readonly kind: 'button' | 'remove';
  readonly key: string;
}
