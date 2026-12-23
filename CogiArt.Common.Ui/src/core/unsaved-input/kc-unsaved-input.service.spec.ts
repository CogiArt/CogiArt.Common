// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { kcReportUnsavedInput } from './kc-report-unsaved-input.helper';
import { KcUnsavedInputService } from './kc-unsaved-input.service';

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
