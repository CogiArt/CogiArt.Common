// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The time a pairing code has left, as whole seconds (never below zero) and as m:ss for the countdown.
 * @param expiresUtc - When the code stops working (ISO 8601)
 * @param nowMs - The current time in milliseconds
 * @param seconds - Whole seconds left
 */
const MS_PER_SECOND = 1000;
const SECONDS_PER_MINUTE = 60;
const SECONDS_DIGITS = 2;

export function remainingSeconds(expiresUtc: string, nowMs: number): number {
  return Math.max(0, Math.floor((Date.parse(expiresUtc) - nowMs) / MS_PER_SECOND));
}

export function formatRemaining(seconds: number): string {
  const minutes = Math.floor(seconds / SECONDS_PER_MINUTE);
  return `${minutes}:${String(seconds % SECONDS_PER_MINUTE).padStart(SECONDS_DIGITS, '0')}`;
}
