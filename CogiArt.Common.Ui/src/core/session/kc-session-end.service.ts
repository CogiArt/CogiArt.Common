// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Says that the owner's session has ended, so that what belongs to that session can be dropped by parts that do not know the auth
 * entry.
 * @param ended - Emits at every end of the session
 * @param end - Says that it has ended
 * @param leaving - Emits every time the person signs out, before the server has answered: the session may still live
 * @param leave - Says that the person signs out, so that secret values leave the page at once; it ends nothing by itself
 */
import { Injectable } from '@angular/core';
import { Observable, Subject } from 'rxjs';

@Injectable({ providedIn: 'root' })
export class KcSessionEndService {
  private readonly ends = new Subject<void>();

  private readonly leaves = new Subject<void>();

  readonly ended: Observable<void> = this.ends.asObservable();
  readonly leaving: Observable<void> = this.leaves.asObservable();

  end(): void {
    this.ends.next();
  }

  leave(): void {
    this.leaves.next();
  }
}
