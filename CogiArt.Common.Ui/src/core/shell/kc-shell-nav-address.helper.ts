// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The address that reports an app's pages to the shell, or null when the shell would drop the whole report.
 * @param items - The pages in rail order
 */
import { KC_SHELL_NAV_ADDRESS_MAX, KC_SHELL_NAV_ITEMS_MAX, KC_SHELL_NAV_PATH } from './kc-shell-nav.constants';
import { kcShellNavItem } from './kc-shell-nav-item.helper';
import { KcShellNavItem } from './kc-shell-nav-item.interface';

export function kcShellNavAddress(items: readonly KcShellNavItem[]): string | null {
  const clean = items.map(kcShellNavItem);
  if (items.length > KC_SHELL_NAV_ITEMS_MAX || clean.includes(null) || new Set(items.map((item) => item.id)).size !== items.length) return null;
  const address = `${KC_SHELL_NAV_PATH}#${encodeURIComponent(JSON.stringify({ items: clean }))}`;
  return address.length <= KC_SHELL_NAV_ADDRESS_MAX ? address : null;
}
