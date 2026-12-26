// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { TestBed } from '@angular/core/testing';
import { TranslateModule } from '@ngx-translate/core';
import { KcSessionEndService } from '../../core/session/kc-session-end.service';
import { KC_FRAME_OUTSIDE } from '../outside/kc-frame-outside.token';
import { KcToastService } from './kc-toast.service';
import { KcToastsComponent } from './kc-toasts.component';

describe('the shared toasts', () => {
  const draw = () => {
    TestBed.configureTestingModule({ imports: [TranslateModule.forRoot()] });
    const fixture = TestBed.createComponent(KcToastsComponent);
    const service = TestBed.inject(KcToastService);
    const host = fixture.nativeElement as HTMLElement;
    const toasts = () => {
      fixture.detectChanges();
      return [...host.querySelectorAll<HTMLElement>('ngb-toast')];
    };
    return { fixture, service, toasts };
  };
  afterEach(() => vi.useRealTimers());

  it('draws each kind with its symbol, its name for screen readers and its way of being said', () => {
    const { service, toasts } = draw();
    service.message('one');
    service.hint('two');
    service.alarm('three');

    expect(toasts().map((toast) => [toast.getAttribute('role'), toast.querySelector('svg')?.dataset['kind'], toast.querySelector('.visually-hidden')?.textContent?.trim()])).toEqual([
      ['status', 'message', 'frame.toast-message:'],
      ['status', 'hint', 'frame.toast-hint:'],
      ['alert', 'alarm', 'frame.toast-alarm:'],
    ]);
  });

  it('lets a message go after 3 seconds, a hint after 8, and keeps an alarm', () => {
    vi.useFakeTimers();
    const { service, toasts } = draw();
    service.message('one');
    service.hint('two');
    service.alarm('three');
    const texts = () => toasts().map((toast) => toast.querySelector('.kc-toast-text')?.textContent);
    texts();

    vi.advanceTimersByTime(3500);
    expect(texts()).toEqual(['two', 'three']);
    vi.advanceTimersByTime(5000);
    expect(texts()).toEqual(['three']);
    vi.advanceTimersByTime(60_000);
    expect(texts()).toEqual(['three']);
  });

  it('waits while the pointer or the focus is on a toast', () => {
    vi.useFakeTimers();
    const { service, toasts } = draw();
    service.message('one');
    toasts()[0].dispatchEvent(new MouseEvent('mouseenter'));
    toasts();

    vi.advanceTimersByTime(10_000);
    expect(toasts()).toHaveLength(1);

    toasts()[0].dispatchEvent(new MouseEvent('mouseleave'));
    toasts();
    vi.advanceTimersByTime(3500);
    expect(toasts()).toHaveLength(0);
  });

  it.each([
    ['a one-line head', 65, '75px'],
    ['a head broken into several lines', 190, '198px'],
  ])('starts below %s', (_, bottom, top) => {
    const head = document.body.appendChild(document.createElement('header'));
    head.className = 'kc-frame-header';
    head.getBoundingClientRect = () => ({ top: 0, bottom, height: bottom }) as DOMRect;
    const { fixture, service, toasts } = draw();

    service.alarm('one');
    toasts();

    expect((fixture.nativeElement as HTMLElement).style.top).toBe(top);
    head.remove();
  });

  it('shows a text as text, no text twice, and not more or longer than the limits', () => {
    const { service, toasts } = draw();
    service.alarm('<img src=x>');
    service.alarm('<img src=x>');
    expect(toasts()).toHaveLength(1);
    expect(toasts()[0].querySelector('img')).toBeNull();

    for (let i = 0; i < 9; i++) service.hint(`h${i}`);
    service.message('x'.repeat(900));
    expect(toasts()).toHaveLength(5);
    expect(service.toasts().at(-1)?.text).toHaveLength(500);
    expect(service.toasts()[0].kind).toBe('alarm');
  });

  it('hands the click of the button back and closes the toast', () => {
    const { service, toasts } = draw();
    let clicks = 0;
    service.message('done', { text: 'Undo', run: () => clicks++ });

    toasts()[0].querySelector<HTMLButtonElement>('.kc-toast-action')!.click();

    expect([clicks, toasts().length]).toEqual([1, 0]);
  });

  it('marks a toast of an app that is not in front with its symbol', () => {
    const { fixture, service, toasts } = draw();
    fixture.componentRef.setInput('front', 'write');
    service.show('hint', 'from the front', undefined, 'write');
    service.show('hint', 'from behind', undefined, 'conduct');

    expect(toasts().map((toast) => toast.querySelector('.kc-toast-app') !== null)).toEqual([false, true]);
  });

  it('empties when the session ends', () => {
    const { service, toasts } = draw();
    service.alarm('a name');

    TestBed.inject(KcSessionEndService).end();

    expect(toasts()).toHaveLength(0);
  });

  it('hands every toast to the frame around the app and draws none itself', () => {
    const handed: unknown[] = [];
    TestBed.configureTestingModule({ providers: [{ provide: KC_FRAME_OUTSIDE, useValue: { toast: (toast: unknown) => handed.push(toast) } }] });
    const service = TestBed.inject(KcToastService);

    service.hint('one');

    expect(handed).toEqual([{ kind: 'hint', text: 'one', actionText: undefined, act: undefined }]);
    expect(service.toasts()).toHaveLength(0);
  });
});
