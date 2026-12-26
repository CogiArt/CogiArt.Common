// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { TemplateRef } from '@angular/core';

/**
 * One bell for all apps, given by the surrounding frame in place of the bell of the app in front.
 * @param count - The number on the bell
 * @param incomplete - True says in the bell's spoken name that not every app is counted
 * @param panel - The content of the panel under the bell
 */
export interface KcOuterBell {
  readonly count: number;
  readonly incomplete: boolean;
  readonly panel: TemplateRef<unknown> | null;
}
