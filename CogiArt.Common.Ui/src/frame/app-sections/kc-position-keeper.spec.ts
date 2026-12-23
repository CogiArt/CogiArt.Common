// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { KcPositionKeeper } from './kc-position-keeper';

describe('KcPositionKeeper', () => {
  let scroller: HTMLElement;
  let content: HTMLElement;
  let target: HTMLElement;
  let offset: number;
  let resized: () => void;
  let disconnected: boolean;
  let keeper: KcPositionKeeper;

  const loadAbove = (height: number): void => {
    offset += height;
    resized();
  };
  const position = (): number => target.getBoundingClientRect().top;

  beforeEach(() => {
    disconnected = false;
    vi.stubGlobal(
      'ResizeObserver',
      class {
        constructor(callback: () => void) {
          resized = callback;
        }
        observe(): void {}
        disconnect(): void {
          disconnected = true;
        }
      },
    );
    scroller = document.createElement('div');
    scroller.style.overflowY = 'auto';
    content = document.createElement('div');
    target = document.createElement('h2');
    content.append(target);
    scroller.append(content);
    document.body.append(scroller);
    Object.defineProperty(scroller, 'scrollHeight', { value: 2000, configurable: true });
    Object.defineProperty(scroller, 'clientHeight', { value: 500, configurable: true });
    offset = 600;
    target.getBoundingClientRect = () => ({ top: offset - scroller.scrollTop }) as DOMRect;
  });

  afterEach(() => {
    keeper.stop();
    scroller.remove();
    vi.unstubAllGlobals();
  });

  const start = (top: number | null): void => {
    keeper = new KcPositionKeeper(target, content, top);
    keeper.start();
  };

  it('puts the heading at the wanted height', () => {
    start(240);

    expect(position()).toBe(240);
  });

  it('uses the top of the scrolling area without a wanted height', () => {
    scroller.getBoundingClientRect = () => ({ top: 70 }) as DOMRect;
    start(null);

    expect(position()).toBe(70);
  });

  it('never puts the heading above the scrolling area, so a wanted height of 0 stays visible below a header', () => {
    scroller.getBoundingClientRect = () => ({ top: 70 }) as DOMRect;
    start(0);

    expect(position()).toBe(70);
  });

  it('corrects again while content loads', () => {
    start(240);

    loadAbove(300);

    expect(position()).toBe(240);
  });

  it.each([
    ['turns the wheel', () => new Event('wheel'), () => scroller],
    ['moves a finger', () => new Event('touchmove'), () => scroller],
    ['presses a scroll key', () => new KeyboardEvent('keydown', { key: 'PageDown', bubbles: true }), () => document.body],
    ['tabs on', () => new KeyboardEvent('keydown', { key: 'Tab', bubbles: true }), () => document.body],
    ['grabs the scrollbar', () => new Event('pointerdown', { bubbles: true }), () => scroller],
  ])('stops as soon as the owner %s', (_label, event, where) => {
    start(240);

    where().dispatchEvent(event());
    loadAbove(300);

    expect(position()).toBe(540);
    expect(disconnected).toBe(true);
  });

  it('keeps correcting while the owner types or clicks in a card', () => {
    const field = document.createElement('input');
    content.append(field);
    start(240);

    field.dispatchEvent(new Event('pointerdown', { bubbles: true }));
    field.dispatchEvent(new KeyboardEvent('keydown', { key: 'a', bubbles: true }));
    field.dispatchEvent(new KeyboardEvent('keydown', { key: ' ', bubbles: true }));
    loadAbove(300);

    expect(position()).toBe(240);
  });

  it('stops when the area is scrolled by something else, for example a screen reader or the app', () => {
    start(240);

    scroller.scrollTop = 100;
    scroller.dispatchEvent(new Event('scroll'));
    const left = position();
    loadAbove(300);

    expect(position()).toBe(left + 300);
  });

  it('goes on after the scroll event of its own correction', () => {
    start(240);

    scroller.dispatchEvent(new Event('scroll'));
    loadAbove(300);

    expect(position()).toBe(240);
  });

  it('goes on when shorter content pulls the area back by itself', () => {
    start(240);

    Object.defineProperty(scroller, 'clientHeight', { value: 1900 });
    scroller.scrollTop = 100;
    scroller.dispatchEvent(new Event('scroll'));
    loadAbove(300);

    expect(position()).toBe(240);
  });

  it('switches scroll anchoring of the browser off while it keeps the position', () => {
    start(240);
    expect(scroller.style.getPropertyValue('overflow-anchor')).toBe('none');

    keeper.stop();

    expect(scroller.style.getPropertyValue('overflow-anchor')).toBe('');
  });
});
