// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * When an app inside a frame looks at its server again for what another window did (the floating input bar, the chat window). Those
 * windows have an address of their own, so a BroadcastChannel does not reach the frame. An app that runs alone never looks: there the
 * channel tells it. The request is a background request (kcBackgroundContext), so looking never keeps a session alive.
 * @param looks - Emits at once when the app comes to the front and then every few seconds while it is seen
 */
import { DOCUMENT, inject, Injectable } from '@angular/core';
import { toObservable } from '@angular/core/rxjs-interop';
import { EMPTY, filter, map, Observable, share, switchMap, timer } from 'rxjs';
import { KC_FRAME_OUTSIDE } from './kc-frame-outside.token';
import { KcFrontService } from './kc-front.service';

export const KC_ELSEWHERE_INTERVAL_MS = 3_000;

@Injectable({ providedIn: 'root' })
export class KcElsewhereService {
  private readonly document = inject(DOCUMENT);
  readonly inFrame = inject(KC_FRAME_OUTSIDE, { optional: true }) !== null;
  readonly looks: Observable<void> = this.inFrame
    ? toObservable(inject(KcFrontService).front).pipe(
        switchMap((front) => (front ? timer(0, KC_ELSEWHERE_INTERVAL_MS) : EMPTY)),
        filter(() => this.document.visibilityState === 'visible'),
        map(() => undefined),
        share(),
      )
    : EMPTY;
}
