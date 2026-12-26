// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { KcLegalLink } from './kc-legal-link.interface';

export interface KcLegalLinksBlock {
  readonly kind: 'links';
  readonly links: readonly KcLegalLink[];
}
