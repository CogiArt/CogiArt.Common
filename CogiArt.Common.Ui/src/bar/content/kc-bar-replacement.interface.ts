// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import type { KcBarButton } from './kc-bar-button.interface';

/** Takes the place of the field: what is to be said instead, and what can be done. */
export interface KcBarReplacement {
  readonly id?: string;
  readonly textId?: string;
  readonly text: string;
  readonly title?: string;
  readonly actions?: readonly KcBarButton[];
}
