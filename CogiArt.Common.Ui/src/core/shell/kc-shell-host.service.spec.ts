// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { DOCUMENT } from '@angular/common';
import { TestBed } from '@angular/core/testing';
import { KcShellHostService } from './kc-shell-host.service';
import { KC_SHELL_MARKER } from './kc-shell.constants';

describe('KcShellHostService', () => {
  const service = (fakeDocument: unknown): KcShellHostService => {
    TestBed.configureTestingModule({ providers: [{ provide: DOCUMENT, useValue: fakeDocument }] });
    return TestBed.inject(KcShellHostService);
  };

  it('is hosted with the announced contract when the window carries the marker', () => {
    const hosted = service({ defaultView: { [KC_SHELL_MARKER]: Object.freeze({ contract: 1 }) } });

    expect(hosted.contract()).toBe(1);
    expect(hosted.isHosted()).toBe(true);
  });

  it('is not hosted in a plain browser window', () => {
    const hosted = service({ defaultView: {} });

    expect(hosted.contract()).toBeNull();
    expect(hosted.isHosted()).toBe(false);
  });

  it('is not hosted when the marker is malformed', () => {
    const hosted = service({ defaultView: { [KC_SHELL_MARKER]: { contract: true } } });

    expect(hosted.contract()).toBeNull();
    expect(hosted.isHosted()).toBe(false);
  });

  it('is not hosted when the document has no window', () => {
    const hosted = service({ defaultView: null });

    expect(hosted.contract()).toBeNull();
    expect(hosted.isHosted()).toBe(false);
  });

  it('reads the marker once, at construction', () => {
    const view: Record<string, unknown> = {};
    const hosted = service({ defaultView: view });

    view[KC_SHELL_MARKER] = { contract: 1 };

    expect(hosted.isHosted()).toBe(false);
  });
});
