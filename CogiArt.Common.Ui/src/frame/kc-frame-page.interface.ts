// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { Type } from '@angular/core';

export interface KcFramePage {
  readonly id: string;
  readonly path: string;
  readonly label: string;
  readonly icon: Type<unknown>;
  readonly symbol?: string;
  readonly count?: number;
}
