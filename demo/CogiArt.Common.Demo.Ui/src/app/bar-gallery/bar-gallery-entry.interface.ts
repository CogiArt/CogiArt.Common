// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { KcBarRoleName } from '@cogiart/common/bar';

export interface BarGalleryEntry {
  readonly role: KcBarRoleName;
  readonly roleName: string;
  readonly text: string;
  readonly multiline: boolean;
  readonly switchable: boolean;
}
