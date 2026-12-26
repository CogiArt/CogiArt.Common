// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { KcLegalBlock } from './kc-legal-block.type';

/**
 * A part of a legal page.
 * @param titleKey - Translation key of its heading; none for an opening text
 */
export interface KcLegalSection {
  readonly id?: string;
  readonly titleKey?: string;
  readonly blocks: readonly KcLegalBlock[];
}
