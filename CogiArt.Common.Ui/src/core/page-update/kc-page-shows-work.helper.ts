// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * True while the page shows something that loading it again would lose: a text field someone typed into,
 * a field a form counts as changed, a filled editable area, an open dialog, blocks collected in the input bar or an input bar that waits for an answer. A field an
 * Angular form calls pristine holds the form's value, not the person's; for any other field kcNoteTyping has to run.
 * @param source - The document to look at
 */
import {
  KC_PAGE_AWAITING_SELECTOR,
  KC_PAGE_CLOSED_SELECTOR,
  KC_PAGE_DIALOG_SELECTOR,
  KC_PAGE_DIRTY_CLASS,
  KC_PAGE_EDITABLE_SELECTOR,
  KC_PAGE_FIELD_SELECTOR,
  KC_PAGE_PRISTINE_CLASS,
  KC_PAGE_SEGMENT_SELECTOR,
  KC_PAGE_UNTYPED_INPUT_TYPES,
} from './kc-page-update.constants';
import { kcHoldsTypedText } from './kc-typed-fields.helper';

type Field = HTMLInputElement | HTMLTextAreaElement | HTMLSelectElement;

function changed(field: Field): boolean {
  if (field.classList.contains(KC_PAGE_DIRTY_CLASS)) return true;
  if (field.classList.contains(KC_PAGE_PRISTINE_CLASS) || !('defaultValue' in field)) return false;
  if (field.readOnly || field.disabled || KC_PAGE_UNTYPED_INPUT_TYPES.has(field.type)) return false;
  return kcHoldsTypedText(field);
}

function holdsInput(source: Document, counts: (element: Element) => boolean): boolean {
  const some = <T extends Element>(selector: string, holds: (element: T) => boolean): boolean =>
    Array.from(source.querySelectorAll<T>(selector)).some((element) => counts(element) && holds(element));
  return (
    some<Field>(KC_PAGE_FIELD_SELECTOR, changed) ||
    some(KC_PAGE_EDITABLE_SELECTOR, (area) => (area.textContent ?? '').trim() !== '') ||
    some(KC_PAGE_SEGMENT_SELECTOR, () => true)
  );
}

function shown(element: Element): boolean {
  if (element.closest(KC_PAGE_CLOSED_SELECTOR) !== null) return false;
  return element.checkVisibility?.({ visibilityProperty: true }) ?? true;
}

export function kcPageShowsWork(source: Document): boolean {
  return (
    holdsInput(source, () => true) ||
    Array.from(source.querySelectorAll(KC_PAGE_DIALOG_SELECTOR)).some(shown) ||
    source.querySelector(KC_PAGE_AWAITING_SELECTOR) !== null
  );
}

/**
 * The same for what is entered outside one element, such as in the other apps of a frame. Dialogs do not count by themselves: that of
 * the app in the element stands outside it too, and may just be closing.
 * @param own - The elements whose content is left out
 */
export function kcPageShowsInputOutside(source: Document, own: readonly Element[]): boolean {
  return holdsInput(source, (element) => !own.some((left) => left.contains(element)));
}
