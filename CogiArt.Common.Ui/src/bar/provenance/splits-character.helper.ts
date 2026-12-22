// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Tells whether a cut at a position of a text would fall between the two halves of a surrogate pair.
 * @param text - The text to cut
 * @param position - Position in UTF-16 code units; the cut is in front of that unit
 */
const HIGH_SURROGATE = /[\uD800-\uDBFF]/;
const LOW_SURROGATE = /[\uDC00-\uDFFF]/;

export function splitsCharacter(text: string, position: number): boolean {
  return HIGH_SURROGATE.test(text.charAt(position - 1)) && LOW_SURROGATE.test(text.charAt(position));
}
