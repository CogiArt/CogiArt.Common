// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * An entry of the app menu as it is drawn.
 * @param current - The app in front; on an own address it has no link
 * @param house - The house, always last, which leads to the shared settings
 * @param icon - The icon of a known role; null shows the letter
 * @param styleClass - The class of a known role, from the library's own table; never built from what a server said
 */
import { Type } from '@angular/core';

export interface KcAppSwitcherItem {
  readonly id: string;
  readonly name: string;
  readonly current: boolean;
  readonly house: boolean;
  readonly icon: Type<unknown> | null;
  readonly letter: string;
  readonly styleClass: string;
  readonly href: string;
}
