// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The number to show at a page: a positive whole number, else 0, which shows nothing.
 * @param value - Anything
 */
export function kcPageCount(value: unknown): number {
  return typeof value === 'number' && Number.isInteger(value) && value > 0 ? value : 0;
}
