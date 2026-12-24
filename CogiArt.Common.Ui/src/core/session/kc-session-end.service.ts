// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Says that the owner's session has ended, so that what belongs to that session can be dropped by parts that do not know the auth
 * entry.
 * @param ended - Emits at every end of the session
 * @param end - Says that it has ended
 */
import { Injectable } from '@angular/core';
import { Observable, Subject } from 'rxjs';

@Injectable({ providedIn: 'root' })
export class KcSessionEndService {
  private readonly ends = new Subject<void>();

  readonly ended: Observable<void> = this.ends.asObservable();

  end(): void {
    this.ends.next();
  }
}
