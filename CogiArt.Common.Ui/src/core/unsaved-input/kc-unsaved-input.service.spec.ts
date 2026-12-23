// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { kcReportUnsavedInput } from './kc-report-unsaved-input.helper';
import { KcUnsavedInputService } from './kc-unsaved-input.service';
import { KcKeepPageService } from '../shell/kc-keep-page.service';

const typed = signal(false);
const shown = signal(false);

@Component({ selector: 'kc-reporting-card', template: '' })
class ReportingComponent {
  constructor() {
    kcReportUnsavedInput({ input: () => typed(), once: () => shown() });
  }
}

describe('KcUnsavedInputService', () => {
  const service = () => TestBed.inject(KcUnsavedInputService);

  beforeEach(() => {
    typed.set(false);
    shown.set(false);
  });

  it('holds nothing without a report', () => {
    expect(service().hasUnsavedInput()).toBe(false);
    expect(service().hasOnceValue()).toBe(false);
  });

  it('follows what a registered report says and forgets it when it unregisters', () => {
    const value = signal(true);
    const forget = service().register({ input: () => value() });

    expect(service().hasUnsavedInput()).toBe(true);
    expect(service().hasOnceValue()).toBe(false);
    value.set(false);
    expect(service().hasUnsavedInput()).toBe(false);
    value.set(true);
    forget();
    expect(service().hasUnsavedInput()).toBe(false);
  });

  it('counts a value shown once as unsaved input', () => {
    service().register({ once: () => true });

    expect(service().hasUnsavedInput()).toBe(true);
    expect(service().hasOnceValue()).toBe(true);
  });

  describe('closing or reloading the page', () => {
    const asks = (): boolean => {
      const event = new Event('beforeunload', { cancelable: true });
      window.dispatchEvent(event);
      return event.defaultPrevented;
    };
    const handlers = (spy: { mock: { calls: unknown[][] } }): number => spy.mock.calls.filter(([type]) => type === 'beforeunload').length;

    afterEach(() => vi.restoreAllMocks());

    it('registers a handler only while a report holds something', () => {
      const added = vi.spyOn(window, 'addEventListener');
      const removed = vi.spyOn(window, 'removeEventListener');
      const value = signal(false);
      service().register({ input: () => value() });
      TestBed.tick();
      expect(handlers(added)).toBe(0);
      expect(asks()).toBe(false);

      value.set(true);
      TestBed.tick();
      expect(handlers(added)).toBe(1);
      expect(asks()).toBe(true);

      value.set(false);
      TestBed.tick();
      expect(handlers(removed)).toBe(1);
      expect(asks()).toBe(false);
    });

    it('reads a plain predicate again after each render and drops it when it is removed', () => {
      const added = vi.spyOn(window, 'addEventListener');
      const removed = vi.spyOn(window, 'removeEventListener');
      let dirty = false;
      const fixture = TestBed.createComponent(ReportingComponent);
      const forget = service().watch(() => dirty);
      fixture.detectChanges();
      TestBed.tick();
      expect(handlers(added)).toBe(0);

      dirty = true;
      typed.set(false);
      fixture.componentRef.changeDetectorRef.markForCheck();
      TestBed.tick();
      expect(handlers(added)).toBe(1);
      expect(asks()).toBe(true);

      forget();
      expect(handlers(removed)).toBe(1);
      expect(asks()).toBe(false);
    });

    it('does not ask for a predicate that no longer answers true, even before the next render', () => {
      let dirty = true;
      service().watch(() => dirty);
      TestBed.tick();
      expect(asks()).toBe(true);

      dirty = false;

      expect(asks()).toBe(false);
    });

    it('does not ask for a navigation that keeps the page, and asks again afterwards', () => {
      vi.useFakeTimers();
      service().register({ input: () => true });
      TestBed.tick();
      let asked: boolean | null = null;

      TestBed.inject(KcKeepPageService).run(() => (asked = asks()));

      expect(asked).toBe(false);
      expect(asks()).toBe(true);
      TestBed.inject(KcKeepPageService).run(() => undefined);
      vi.advanceTimersByTime(5000);
      expect(asks()).toBe(true);
      vi.useRealTimers();
    });
  });

  it('keeps a report of a component until the component ends', () => {
    const fixture = TestBed.createComponent(ReportingComponent);
    fixture.detectChanges();
    expect(service().hasUnsavedInput()).toBe(false);

    shown.set(true);
    expect(service().hasOnceValue()).toBe(true);

    fixture.destroy();
    expect(service().hasUnsavedInput()).toBe(false);
  });
});
