// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { inject, Injectable, ListenerOptions, NgZone } from '@angular/core';
import { EVENT_MANAGER_PLUGINS, EventManager } from '@angular/platform-browser';
import { KcFrontService } from './kc-front.service';

const GATED = /^(?:keydown|keypress)(?:\.|$)/;

/**
 * Key presses reach the listeners of an app only while it is in front, so the talk key and the shortcuts of a hidden app do
 * nothing, whether bound as (keydown) or with a key name. A released key still arrives, so nothing stays held.
 */
@Injectable()
export class KcFrontEventManager extends EventManager {
  private readonly front = inject(KcFrontService).front;

  constructor() {
    super(inject(EVENT_MANAGER_PLUGINS), inject(NgZone));
  }

  /* The base class types listeners as Function. */
  // eslint-disable-next-line @typescript-eslint/no-unsafe-function-type
  override addEventListener(target: HTMLElement, eventName: string, handler: Function, options?: ListenerOptions): Function {
    if (!GATED.test(eventName)) return super.addEventListener(target, eventName, handler, options);
    const gated = (event: Event): unknown => (this.front() ? handler(event) : undefined);
    return super.addEventListener(target, eventName, gated, options);
  }
}
