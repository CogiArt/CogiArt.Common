// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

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
