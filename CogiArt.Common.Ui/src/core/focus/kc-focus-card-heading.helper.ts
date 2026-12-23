// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Moves the focus to the heading of a card, for a command whose button is gone or disabled afterwards, such as a confirmed delete.
 * The heading stays while the list reloads and confirms nothing.
 * @param card - The element of the card; nothing happens when it has no heading
 */
const CARD_HEADING = '.card-head .container-header';

export function focusCardHeading(card: HTMLElement): void {
  const heading = card.querySelector<HTMLElement>(CARD_HEADING);
  if (heading === null) return;
  heading.tabIndex = -1;
  heading.focus();
}
