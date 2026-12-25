// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Says whether the page has been visible and in front for a while without a break. Every change of focus or visibility, and every
 * restart, begins the wait anew, so a click meant for another window never lands on a yes.
 * @param ready - True once the wait is over and the page is still in front
 * @param restart - Begins the wait, for example when other content is shown
 */
import { DOCUMENT } from '@angular/common';
import { DestroyRef, inject, Injectable, signal } from '@angular/core';
import { KC_CONFIRM_ARM_MS } from './kc-confirm.constants';

@Injectable()
export class KcConfirmFrontService {
  private readonly document = inject(DOCUMENT);
  private readonly waited = signal(false);
  private timer: ReturnType<typeof setTimeout> | undefined;

  readonly ready = this.waited.asReadonly();

  constructor() {
    const view = this.document.defaultView;
    const restart = (): void => this.restart();
    view?.addEventListener('focus', restart);
    view?.addEventListener('blur', restart);
    this.document.addEventListener('visibilitychange', restart);
    inject(DestroyRef).onDestroy(() => {
      clearTimeout(this.timer);
      view?.removeEventListener('focus', restart);
      view?.removeEventListener('blur', restart);
      this.document.removeEventListener('visibilitychange', restart);
    });
  }

  restart(): void {
    clearTimeout(this.timer);
    this.waited.set(false);
    if (this.inFront()) this.timer = setTimeout(() => this.waited.set(this.inFront()), KC_CONFIRM_ARM_MS);
  }

  /** Asked again at the click itself. */
  inFront(): boolean {
    return this.document.visibilityState === 'visible' && this.document.hasFocus();
  }
}
