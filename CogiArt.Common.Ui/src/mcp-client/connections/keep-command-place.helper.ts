// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Keeps a pressed command where it is on the screen when the next render takes something away above it: the page scrolls by as much
 * before it is painted. The browser's own scroll anchoring is off for that moment, so the two do not add up.
 * @param command - The pressed command; nothing happens when the render takes it away too
 * @param injector - The injector of the component whose view changes
 */
import { afterNextRender, Injector } from '@angular/core';

const SCROLLING_OVERFLOWS: readonly string[] = ['auto', 'scroll'];
const ANCHOR_PROPERTY = 'overflow-anchor';
const ANCHOR_OFF = 'none';

export function keepCommandPlace(command: HTMLElement, injector: Injector): void {
  const area = scrollingArea(command);
  const top = command.getBoundingClientRect().top;
  const anchoring = area.style.getPropertyValue(ANCHOR_PROPERTY);
  area.style.setProperty(ANCHOR_PROPERTY, ANCHOR_OFF);
  afterNextRender(
    () => {
      if (command.isConnected) area.scrollTop += command.getBoundingClientRect().top - top;
      area.style.setProperty(ANCHOR_PROPERTY, anchoring);
    },
    { injector },
  );
}

/** The body of a card scrolls sideways and so counts as a scrolling area by its style; only one with more than it shows can move the command. */
function scrollingArea(command: HTMLElement): HTMLElement {
  const document = command.ownerDocument;
  for (let element = command.parentElement; element !== null; element = element.parentElement) {
    const overflows = element.scrollHeight > element.clientHeight;
    if (overflows && SCROLLING_OVERFLOWS.includes(document.defaultView?.getComputedStyle(element).overflowY ?? '')) return element;
  }
  return document.documentElement;
}
