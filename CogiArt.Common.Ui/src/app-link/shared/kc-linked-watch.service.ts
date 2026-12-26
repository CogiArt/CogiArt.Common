// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * For an app with a linked source: asks the source for news when the app starts, when its window comes to the front and when a
 * card with shared values opens. The app calls start once after sign-in. Inside a frame around several apps it never asks: the frame
 * lets no page reach the connection, and the app's server asks by itself.
 */
import { DOCUMENT } from '@angular/common';
import { DestroyRef, inject, Injectable } from '@angular/core';
import { tap } from 'rxjs';
import { KC_FRAME_OUTSIDE } from '../../frame/outside/kc-frame-outside.token';
import { KcLinkedRefreshService } from '../../core/linked/kc-linked-refresh.service';
import { DataAppLinkService } from './data-app-link.service';
import { KcLinkedPictureService } from './kc-linked-picture.service';

@Injectable({ providedIn: 'root' })
export class KcLinkedWatchService {
  private readonly linked = inject(KcLinkedRefreshService);
  private readonly api = inject(DataAppLinkService);
  private readonly pictures = inject(KcLinkedPictureService);
  private readonly document = inject(DOCUMENT);
  private readonly destroyRef = inject(DestroyRef);
  private started = inject(KC_FRAME_OUTSIDE, { optional: true }) !== null;

  start(): void {
    if (this.started) return;
    this.started = true;
    this.linked.register(() => this.api.refresh(true).pipe(tap((status) => this.pictures.accept(status))));
    const ask = (): void => {
      if (this.document.visibilityState === 'visible') this.linked.request();
    };
    const view = this.document.defaultView;
    this.document.addEventListener('visibilitychange', ask);
    view?.addEventListener('focus', ask);
    this.destroyRef.onDestroy(() => {
      this.document.removeEventListener('visibilitychange', ask);
      view?.removeEventListener('focus', ask);
    });
    this.linked.request();
  }
}
