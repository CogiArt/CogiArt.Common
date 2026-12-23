// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * A page or settings section of an app as plain data, or null for anything that is not one: the id and the icon are short names,
 * the label is plain text without control characters and without characters that turn the reading direction, the group is left out
 * or "settings". Only these fields come through.
 * @param value - Anything
 */
import { KC_SHELL_NAV_LABEL_MAX, KC_SHELL_NAV_NAME_PATTERN, KC_SHELL_NAV_SETTINGS_GROUP } from './kc-shell-nav.constants';
import { KcShellNavItem } from './kc-shell-nav-item.interface';

const UNREADABLE_CHARACTER = /[\p{Cc}\u202a-\u202e\u2066-\u2069]/u;

export function kcShellNavItem(value: unknown): KcShellNavItem | null {
  if (typeof value !== 'object' || value === null) return null;
  const { id, label, icon, group } = value as Readonly<Record<string, unknown>>;
  if (typeof id !== 'string' || typeof icon !== 'string' || typeof label !== 'string') return null;
  const named = KC_SHELL_NAV_NAME_PATTERN.test(id) && KC_SHELL_NAV_NAME_PATTERN.test(icon);
  const readable = label.trim() !== '' && label.length <= KC_SHELL_NAV_LABEL_MAX && !UNREADABLE_CHARACTER.test(label);
  if (!named || !readable || (group !== undefined && group !== KC_SHELL_NAV_SETTINGS_GROUP)) return null;
  return group === undefined ? { id, label, icon } : { id, label, icon, group };
}
