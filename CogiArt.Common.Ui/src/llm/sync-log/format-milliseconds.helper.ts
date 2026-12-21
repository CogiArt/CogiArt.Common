// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Shows how long a test call of the model update took, in the units of the UI language: below one second in milliseconds, else in
 * seconds with at most one decimal.
 * @param milliseconds - Duration in milliseconds
 * @param language - UI language
 */
const MILLISECONDS_PER_SECOND = 1000;

export function formatMilliseconds(milliseconds: number, language: string): string {
  if (milliseconds < MILLISECONDS_PER_SECOND) {
    return new Intl.NumberFormat(language, { style: 'unit', unit: 'millisecond', unitDisplay: 'short', maximumFractionDigits: 0 }).format(
      Math.max(0, milliseconds),
    );
  }
  return new Intl.NumberFormat(language, { style: 'unit', unit: 'second', unitDisplay: 'short', maximumFractionDigits: 1 }).format(
    milliseconds / MILLISECONDS_PER_SECOND,
  );
}
