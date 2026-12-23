// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Keeps a heading at one height of the window while the content around it loads, until the owner scrolls: wheel, finger, a key
 * that scrolls, Tab, a grab of the scrollbar or any other move of the scrolling area it did not make itself.
 * @param target - The heading
 * @param content - The element whose size changes are followed, together with the direct children of the scrolling area
 * @param top - Wanted distance from the top of the window in CSS pixels; null means the top of the scrolling area, and a height
 * above that area (under the header) counts as its top
 */
const KEY_EVENT = 'keydown';
const POINTER_EVENT = 'pointerdown';
const SCROLL_EVENT = 'scroll';
const OWNER_EVENTS = ['wheel', 'touchmove', KEY_EVENT, POINTER_EVENT, SCROLL_EVENT] as const;
const ROUNDING_PIXELS = 1;
const SCROLL_KEYS: ReadonlySet<string> = new Set(['ArrowUp', 'ArrowDown', 'PageUp', 'PageDown', 'Home', 'End', ' ']);
const FOCUS_KEY = 'Tab';
const KEY_CONSUMERS = 'input, textarea, select, button, a, [contenteditable]';
const SCROLLING_OVERFLOWS: ReadonlySet<string> = new Set(['auto', 'scroll']);
const ANCHOR_PROPERTY = 'overflow-anchor';
const ANCHOR_OFF = 'none';
const LISTENER_OPTIONS = { capture: true, passive: true } as const;

export class KcPositionKeeper {
  private scroller: HTMLElement | null = null;
  private observer: ResizeObserver | null = null;
  private anchoring = '';
  private position = 0;
  private readonly onOwnerEvent = (event: Event): void => {
    if (this.scrolls(event)) this.stop();
  };

  constructor(
    private readonly target: HTMLElement,
    private readonly content: HTMLElement,
    private readonly top: number | null,
  ) {}

  start(): void {
    const scroller = this.scrollingArea();
    this.scroller = scroller;
    this.anchoring = scroller.style.getPropertyValue(ANCHOR_PROPERTY);
    scroller.style.setProperty(ANCHOR_PROPERTY, ANCHOR_OFF);
    this.position = scroller.scrollTop;
    OWNER_EVENTS.forEach((name) => this.target.ownerDocument.addEventListener(name, this.onOwnerEvent, LISTENER_OPTIONS));
    this.correct();
    if (typeof ResizeObserver === 'undefined') return;
    this.observer = new ResizeObserver(() => this.correct());
    for (const element of [this.content, ...Array.from(scroller.children)]) this.observer.observe(element);
  }

  stop(): void {
    if (this.scroller === null) return;
    this.scroller.style.setProperty(ANCHOR_PROPERTY, this.anchoring);
    this.scroller = null;
    this.observer?.disconnect();
    this.observer = null;
    OWNER_EVENTS.forEach((name) => this.target.ownerDocument.removeEventListener(name, this.onOwnerEvent, LISTENER_OPTIONS));
  }

  private correct(): void {
    const scroller = this.scroller;
    if (scroller === null) return;
    const areaTop = scroller === this.target.ownerDocument.documentElement ? 0 : scroller.getBoundingClientRect().top;
    const wanted = Math.max(this.top ?? areaTop, areaTop);
    const distance = Math.round(this.target.getBoundingClientRect().top - wanted);
    if (distance !== 0) scroller.scrollTop += distance;
    this.position = scroller.scrollTop;
  }

  private scrollingArea(): HTMLElement {
    const document = this.target.ownerDocument;
    for (let element = this.target.parentElement; element !== null; element = element.parentElement) {
      if (SCROLLING_OVERFLOWS.has(document.defaultView?.getComputedStyle(element).overflowY ?? '')) return element;
    }
    return document.documentElement;
  }

  private movedByOthers(target: EventTarget | null): boolean {
    const scroller = this.scroller;
    const document = this.target.ownerDocument;
    if (scroller === null || (target !== scroller && !(target === document && scroller === document.documentElement))) return false;
    const current = scroller.scrollTop;
    if (Math.abs(current - this.position) <= ROUNDING_PIXELS) return false;
    const shrunk = current < this.position && current >= scroller.scrollHeight - scroller.clientHeight - ROUNDING_PIXELS;
    if (shrunk) this.position = current;
    return !shrunk;
  }

  private scrolls(event: Event): boolean {
    if (event.type === SCROLL_EVENT) return this.movedByOthers(event.target);
    if (event.type === POINTER_EVENT) return event.target === this.scroller;
    if (event.type !== KEY_EVENT) return true;
    const { key } = event as KeyboardEvent;
    if (key === FOCUS_KEY) return true;
    return SCROLL_KEYS.has(key) && (event.target as Element).closest(KEY_CONSUMERS) === null;
  }
}
