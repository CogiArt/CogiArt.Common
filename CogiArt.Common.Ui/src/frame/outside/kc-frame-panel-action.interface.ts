// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/** A command of the app in the head of its chat panel. */
export interface KcFramePanelAction {
  readonly key: string;
  readonly label: string;
  /** A name of the bar's symbol table; an unknown one gets a neutral symbol. */
  readonly icon: string;
  readonly disabled?: boolean;
}
