// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Cuts a text to a field limit without ever leaving half a character: a surrogate pair that would straddle the limit is left
 * out whole, because a lone surrogate is refused by the client shell.
 * @param text - The text to cut
 * @param maxUnits - The limit in UTF-16 code units (JS length); zero or less gives an empty text
 */
import { splitsCharacter } from './provenance/splits-character.helper';

export function kcCutText(text: string, maxUnits: number): string {
  const end = Math.max(0, Math.min(maxUnits, text.length));
  return text.slice(0, splitsCharacter(text, end) ? end - 1 : end);
}
