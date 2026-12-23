// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/** Only one proof dialog at a time: the next one opens when the one before has been answered or given up. */
import { Injectable } from '@angular/core';
import { Observable, Subscription } from 'rxjs';

@Injectable({ providedIn: 'root' })
export class KcOwnProofTurns {
  private last: Promise<void> = Promise.resolve();

  take<T>(run: () => Observable<T>): Observable<T> {
    return new Observable<T>((subscriber) => {
      let release = (): void => undefined;
      const mine = new Promise<void>((resolve) => (release = resolve));
      const before = this.last;
      this.last = before.then(() => mine);
      let running: Subscription | null = null;
      let given = false;
      void before.then(() => {
        if (!given) running = run().subscribe(subscriber);
      });
      return () => {
        given = true;
        running?.unsubscribe();
        release();
      };
    });
  }
}
