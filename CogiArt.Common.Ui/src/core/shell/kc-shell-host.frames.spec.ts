// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { DOCUMENT } from '@angular/common';
import { TestBed } from '@angular/core/testing';
import { KcShellHostService } from './kc-shell-host.service';
import { KC_SHELL_MARKER } from './kc-shell.constants';

describe('the shell marker across frames (jsdom)', () => {
  let frame: HTMLIFrameElement;

  const frameWindow = (): Window => frame.contentWindow as Window;

  const serviceOf = (document: Document): KcShellHostService => {
    TestBed.configureTestingModule({ providers: [{ provide: DOCUMENT, useValue: document }] });
    return TestBed.inject(KcShellHostService);
  };

  beforeEach(() => {
    frame = document.createElement('iframe');
    document.body.appendChild(frame);
  });

  afterEach(() => {
    frame.remove();
    Reflect.deleteProperty(window, KC_SHELL_MARKER);
  });

  it('a marker defined on the top window is NOT visible in the window of the child frame', () => {
    Reflect.set(window, KC_SHELL_MARKER, Object.freeze({ contract: 1 }));

    expect(Reflect.get(frameWindow(), KC_SHELL_MARKER)).toBeUndefined();
  });

  it('a marker defined only on the child frame is NOT visible in the top window', () => {
    Reflect.set(frameWindow(), KC_SHELL_MARKER, Object.freeze({ contract: 1 }));

    expect(Reflect.get(window, KC_SHELL_MARKER)).toBeUndefined();
  });

  it('the service reads only its own document window: a page in a child frame is not hosted when only the top window is marked', () => {
    Reflect.set(window, KC_SHELL_MARKER, Object.freeze({ contract: 1 }));

    expect(serviceOf(frame.contentDocument as Document).isHosted()).toBe(false);
  });

  it('the service in the top window is not hosted when only the child frame is marked', () => {
    Reflect.set(frameWindow(), KC_SHELL_MARKER, Object.freeze({ contract: 1 }));

    expect(serviceOf(document).isHosted()).toBe(false);
  });

  it('the service in a child frame is hosted when that frame window carries the marker itself', () => {
    Reflect.set(frameWindow(), KC_SHELL_MARKER, Object.freeze({ contract: 1 }));

    expect(serviceOf(frame.contentDocument as Document).contract()).toBe(1);
  });
});
