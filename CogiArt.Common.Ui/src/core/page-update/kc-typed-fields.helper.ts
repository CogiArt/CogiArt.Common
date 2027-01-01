// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Tells a field someone typed into from one the app filled: a [value] binding sets only the value, so a comparison with the initial value
 * alone takes stored text for a draft. What a field held before the typing stays with the element itself, because the apps of a frame run
 * their own copies of this code over one document.
 */
import { KC_PAGE_BAR_FIELD_SELECTOR } from './kc-page-update.constants';

const TYPING = Symbol.for('cogiart.typing');

type TypedField = HTMLInputElement | HTMLTextAreaElement;
type Watched = TypedField & { [TYPING]?: { before: string; typed: boolean } };

function watched(event: Event): Watched | null {
  const target = event.target;
  return target instanceof HTMLInputElement || target instanceof HTMLTextAreaElement ? target : null;
}

/**
 * Notes from now on what is typed in the document.
 * @returns Ends it
 */
export function kcNoteTyping(source: Document): () => void {
  const entered = (event: Event): void => {
    const field = watched(event);
    if (field !== null && field[TYPING]?.typed !== true) field[TYPING] = { before: field.value, typed: false };
  };
  const typed = (event: Event): void => {
    const field = watched(event);
    if (field !== null) field[TYPING] = { before: field[TYPING]?.before ?? field.defaultValue, typed: true };
  };
  source.addEventListener('focusin', entered, true);
  source.addEventListener('input', typed, true);
  return () => {
    source.removeEventListener('focusin', entered, true);
    source.removeEventListener('input', typed, true);
  };
}

/** The field of an input bar counts by its text alone: no stored text stands there, and dictated words come without typing. */
export function kcHoldsTypedText(field: TypedField): boolean {
  if (field.matches(KC_PAGE_BAR_FIELD_SELECTOR)) return field.value !== field.defaultValue;
  const typing = (field as Watched)[TYPING];
  return typing?.typed === true && field.value !== typing.before;
}
