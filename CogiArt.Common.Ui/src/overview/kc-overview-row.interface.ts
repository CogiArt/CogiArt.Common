// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { Params } from '@angular/router';
import { IconDefinition } from '@fortawesome/free-solid-svg-icons';

/** One entry of a list on an overview card: a symbol with its name, a title, a time and where it leads. */
export interface KcOverviewRow {
  readonly id: string;
  readonly icon: IconDefinition;
  readonly iconLabel: string;
  readonly title: string;
  readonly time: string;
  readonly path: string;
  readonly query?: Params;
}
