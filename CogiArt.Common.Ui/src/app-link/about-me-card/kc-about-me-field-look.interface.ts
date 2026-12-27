// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/** How the card shows one field; a field the server names without a look is left out. */
export interface AboutMeFieldLook {
  readonly labelKey: string;
  readonly control: 'choice' | 'line' | 'area';
}
