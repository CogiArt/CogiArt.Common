// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { DOCUMENT } from '@angular/common';
import { inject, Injectable } from '@angular/core';
import { EventManagerPlugin } from '@angular/platform-browser';
import { KcFrontService } from './kc-front.service';

const GATED: ReadonlySet<string> = new Set(['keydown', 'keypress']);

/**
 * Key presses reach the listeners of an app only while it is in front, so the talk key and the shortcuts of a hidden app do
 * nothing. A released key still arrives, so nothing stays held.
 */
@Injectable()
export class KcFrontEventsPlugin extends EventManagerPlugin {
  private readonly front = inject(KcFrontService).front;

  constructor() {
    super(inject(DOCUMENT));
  }

  override supports(eventName: string): boolean {
    return GATED.has(eventName);
  }

  override addEventListener(element: HTMLElement, eventName: string, handler: (event: Event) => void, options?: AddEventListenerOptions): () => void {
    const gated = (event: Event): void => {
      if (this.front()) handler(event);
    };
    element.addEventListener(eventName, gated, options);
    return () => element.removeEventListener(eventName, gated, options);
  }
}
