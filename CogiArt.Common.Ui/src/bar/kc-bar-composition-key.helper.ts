// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Tells whether a key event belongs to an input-method composition, where keys such as Enter and Escape act on the composition and not on the app.
 * @param event - The keyboard event
 */
import { COMPOSITION_KEY_CODE } from './field/kc-bar-field.constants';

export function isCompositionKey(event: KeyboardEvent): boolean {
  return event.isComposing || event.keyCode === COMPOSITION_KEY_CODE;
}
