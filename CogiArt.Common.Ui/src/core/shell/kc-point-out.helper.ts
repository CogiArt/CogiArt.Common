// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Points out the card of a shown page once it is drawn: scrolls it into view, outlines it for a moment and gives it the focus,
 * so that a screen reader reads it. A page no card names stays as it is.
 * @param document - The document that holds the card
 * @param shown - The page as "role/page"
 */
import { KC_POINT_OUT_MARK_MS, KC_POINT_OUT_OUTLINE, KC_POINT_OUT_RETRIES, KC_POINT_OUT_RETRY_MS, KC_SHOWN_ATTRIBUTE } from './kc-point-out.constants';

export function kcPointOut(document: Document, shown: string, retries = KC_POINT_OUT_RETRIES): void {
  const card = [...document.querySelectorAll<HTMLElement>(`[${KC_SHOWN_ATTRIBUTE}]`)].find((element) => element.getAttribute(KC_SHOWN_ATTRIBUTE) === shown);
  if (card) unfold(document, card);
  if (!card || card.getClientRects().length === 0) {
    if (retries > 0) setTimeout(() => kcPointOut(document, shown, retries - 1), KC_POINT_OUT_RETRY_MS);
    return;
  }

  if (!card.hasAttribute('tabindex')) card.setAttribute('tabindex', '-1');
  card.scrollIntoView({ block: 'center' });
  card.focus({ preventScroll: true });
  card.style.outline = KC_POINT_OUT_OUTLINE;
  setTimeout(() => (card.style.outline = ''), KC_POINT_OUT_MARK_MS);
}

/** Opens every folded section the card lies in, by the button that belongs to its body. */
function unfold(document: Document, card: HTMLElement): void {
  for (let body = card.closest<HTMLElement>('[hidden]'); body?.id; body = body.parentElement?.closest<HTMLElement>('[hidden]') ?? null) {
    document.querySelector<HTMLElement>(`[aria-controls="${body.id}"][aria-expanded="false"]`)?.click();
  }
}
