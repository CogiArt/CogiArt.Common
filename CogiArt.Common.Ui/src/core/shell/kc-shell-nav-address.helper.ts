// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The address that reports an app's pages and settings sections to the shell, or null when the shell would drop the whole report.
 * @param items - The pages in rail order and the settings sections in their order; each group has its own limit
 */
import { KC_SHELL_NAV_ADDRESS_MAX, KC_SHELL_NAV_ITEMS_MAX, KC_SHELL_NAV_PATH } from './kc-shell-nav.constants';
import { kcShellNavItem } from './kc-shell-nav-item.helper';
import { KcShellNavItem } from './kc-shell-nav-item.interface';

export function kcShellNavAddress(items: readonly KcShellNavItem[]): string | null {
  const clean = items.map(kcShellNavItem);
  const sections = items.filter((item) => item.group !== undefined).length;
  if (Math.max(sections, items.length - sections) > KC_SHELL_NAV_ITEMS_MAX || clean.includes(null) || new Set(items.map((item) => item.id)).size !== items.length) return null;
  const address = `${KC_SHELL_NAV_PATH}#${encodeURIComponent(JSON.stringify({ items: clean }))}`;
  return address.length <= KC_SHELL_NAV_ADDRESS_MAX ? address : null;
}
