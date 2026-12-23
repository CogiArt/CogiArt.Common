// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { KcSectionPage } from './kc-section-page.type';

export interface KcSectionsConfig {
  readonly paths?: Readonly<Partial<Record<KcSectionPage, string>>>;
  readonly hasUnsavedInput?: () => boolean;
}
