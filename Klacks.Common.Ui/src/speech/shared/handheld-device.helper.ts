// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

const HANDHELD = /Android|iPhone|iPad|iPod|Mobile/;
const MAC = /Macintosh/;

/**
 * Says whether the browser runs on a phone or tablet, which has no space bar to hold. The pointer media queries do not tell: a
 * computer with a touch screen may report a finger as its only pointer. An iPad calls itself a Mac, but a Mac has no touch screen.
 * @param userAgent - What the browser calls itself
 * @param maxTouchPoints - How many fingers the screen takes at once; 0 without a touch screen
 */
export function isHandheldDevice(userAgent: string, maxTouchPoints: number): boolean {
  return HANDHELD.test(userAgent) || (MAC.test(userAgent) && maxTouchPoints > 1);
}
