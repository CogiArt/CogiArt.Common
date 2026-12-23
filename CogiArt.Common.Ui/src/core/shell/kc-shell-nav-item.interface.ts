// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export interface KcShellNavItem {
  readonly id: string;
  readonly label: string;
  readonly icon: string;
  /** Left out: a page of the app. "settings": a section of the app's settings. */
  readonly group?: 'settings';
}
