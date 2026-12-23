// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { KcSectionKey } from './kc-section-key.type';
import { KcSectionPage } from './kc-section-page.type';

export interface KcSectionJump {
  readonly page: KcSectionPage;
  readonly section: KcSectionKey;
  readonly top: number | null;
}
