// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The toasts of a page, once for all: three kinds, no identical text twice, all gone when the session ends. In an app that runs
 * inside a frame they are handed to the frame, which alone draws them. Texts are given already translated and are only ever
 * shown as text.
 */
import { inject, Injectable, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { KcBarRoleName } from '../../bar/kc-bar-role.type';
import { KcSessionEndService } from '../../core/session/kc-session-end.service';
import { KC_FRAME_OUTSIDE } from '../outside/kc-frame-outside.token';
import { KcToastAction } from './kc-toast-action.interface';
import { KcToastKind } from './kc-toast-kind.type';
import { KC_TOAST_DELAY_MS, KC_TOAST_MAX_ACTION_TEXT, KC_TOAST_MAX_COUNT, KC_TOAST_MAX_TEXT } from './kc-toast.constants';
import { KcToast } from './kc-toast.interface';

@Injectable({ providedIn: 'root' })
export class KcToastService {
  private readonly outside = inject(KC_FRAME_OUTSIDE, { optional: true });
  private readonly list = signal<readonly KcToast[]>([]);
  private next = 0;

  readonly toasts = this.list.asReadonly();

  constructor() {
    inject(KcSessionEndService)
      .ended.pipe(takeUntilDestroyed())
      .subscribe(() => this.clear());
  }

  message(text: string, action?: KcToastAction): void {
    this.show('message', text, action);
  }

  hint(text: string, action?: KcToastAction): void {
    this.show('hint', text, action);
  }

  alarm(text: string, action?: KcToastAction): void {
    this.show('alarm', text, action);
  }

  show(kind: KcToastKind, text: string, action?: KcToastAction, app?: KcBarRoleName): void {
    const known: KcToastKind = Object.hasOwn(KC_TOAST_DELAY_MS, kind) ? kind : 'hint';
    const shown = String(text ?? '').slice(0, KC_TOAST_MAX_TEXT);
    if (shown === '') return;
    const button = action === undefined ? undefined : { text: String(action.text).slice(0, KC_TOAST_MAX_ACTION_TEXT), run: action.run };
    if (this.outside !== null) {
      this.outside.toast({ kind: known, text: shown, actionText: button?.text, act: button?.run });
      return;
    }
    // A second "done" with a button of its own replaces the first, so it keeps its own undo.
    if (button === undefined && this.list().some((toast) => toast.text === shown)) return;
    const toast: KcToast = { id: ++this.next, kind: known, text: shown, action: button, app };
    this.list.update((toasts) => {
      const all = [...toasts.filter((other) => other.text !== shown), toast];
      while (all.length > KC_TOAST_MAX_COUNT) {
        const passing = all.findIndex((other) => other.kind !== 'alarm');
        all.splice(passing < 0 || passing === all.length - 1 ? 0 : passing, 1);
      }
      return all;
    });
  }

  remove(id: number): void {
    this.list.update((toasts) => toasts.filter((toast) => toast.id !== id));
  }

  clear(): void {
    this.list.set([]);
  }
}
