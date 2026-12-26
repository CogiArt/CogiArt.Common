// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { KcLegalLinksBlock } from './kc-legal-links-block.interface';
import { KcLegalListBlock } from './kc-legal-list-block.interface';
import { KcLegalTextBlock } from './kc-legal-text-block.interface';

export type KcLegalBlock = KcLegalTextBlock | KcLegalListBlock | KcLegalLinksBlock;
