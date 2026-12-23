// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Only one proof dialog at a time: the next one opens when the one before has been answered or given up. A sign-out (the session
 * state turns signed out, or the shell says so) gives up the open one and every waiting one.
 */
import { effect, inject, Injectable } from '@angular/core';
import { Observable, Subject, Subscription } from 'rxjs';
import { KcShellBridgeService, KcShellMessageType } from '../../core';
import { SessionStateService } from '../shared/session-state.service';

@Injectable({ providedIn: 'root' })
export class KcOwnProofTurns {
  private readonly session = inject(SessionStateService);
  private readonly ended = new Subject<void>();
  private last: Promise<void> = Promise.resolve();

  constructor() {
    inject(KcShellBridgeService).onMessage((message) => {
      if (message.type === KcShellMessageType.SIGNED_OUT) this.ended.next();
    });
    effect(() => {
      if (this.session.state()?.state === 'SignedOut') this.ended.next();
    });
  }

  /** Runs when the turn has come; emits givenUp and completes when the session ends first. */
  take<T>(run: () => Observable<T>, givenUp: T): Observable<T> {
    return new Observable<T>((subscriber) => {
      let release = (): void => undefined;
      const mine = new Promise<void>((resolve) => (release = resolve));
      const before = this.last;
      this.last = before.then(() => mine);
      let running: Subscription | null = null;
      let given = false;
      const signOut = this.ended.subscribe(() => {
        subscriber.next(givenUp);
        subscriber.complete();
      });
      void before.then(() => {
        if (!given) running = run().subscribe(subscriber);
      });
      return () => {
        given = true;
        signOut.unsubscribe();
        running?.unsubscribe();
        release();
      };
    });
  }
}
