// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * A page of an app as plain data, or null for anything that is not one: the id and the icon are short names, the label is plain
 * text without control characters. Only these three fields come through.
 * @param value - Anything
 */
import { KC_SHELL_NAV_LABEL_MAX, KC_SHELL_NAV_NAME_PATTERN } from './kc-shell-nav.constants';
import { KcShellNavItem } from './kc-shell-nav-item.interface';

const CONTROL_CHARACTER = /\p{Cc}/u;

export function kcShellNavItem(value: unknown): KcShellNavItem | null {
  if (typeof value !== 'object' || value === null) return null;
  const { id, label, icon } = value as Readonly<Record<string, unknown>>;
  if (typeof id !== 'string' || typeof icon !== 'string' || typeof label !== 'string') return null;
  const named = KC_SHELL_NAV_NAME_PATTERN.test(id) && KC_SHELL_NAV_NAME_PATTERN.test(icon);
  const readable = label.trim() !== '' && label.length <= KC_SHELL_NAV_LABEL_MAX && !CONTROL_CHARACTER.test(label);
  return named && readable ? { id, label, icon } : null;
}
