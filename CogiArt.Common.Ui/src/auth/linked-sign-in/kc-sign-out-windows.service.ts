// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Lets the windows of one app at one address in one browser tell each other about a sign-out. Two fixed words are all that goes between
 * them: the person signs out (secret values leave the other pages too), and the session has ended. Only an app that names its channel
 * takes part. What is heard is never passed on, so the windows cannot answer each other for ever.
 * @param open - Takes part from now on, under the name all windows of the app share; a second call changes nothing
 * @param sayLeaving - The person signs out here; the server has not answered yet
 * @param sayEnded - The server has confirmed the end of the session
 * @param ended - Another window has said so
 * @param shownByHost - True while KcShellSignOutService has a host that shows the end in this window
 */
import { DestroyRef, inject, Injectable } from '@angular/core';
import { Observable, Subject } from 'rxjs';
import { KcSessionEndService } from '../../core';

const LEAVING_WORD = 'leaving';
const ENDED_WORD = 'signed-out';

@Injectable({ providedIn: 'root' })
export class KcSignOutWindowsService {
  private readonly sessionEnd = inject(KcSessionEndService);
  private readonly heardEnd = new Subject<void>();
  private channel: BroadcastChannel | null = null;

  readonly ended: Observable<void> = this.heardEnd.asObservable();
  shownByHost = false;

  constructor() {
    inject(DestroyRef).onDestroy(() => this.channel?.close());
  }

  open(name: string): void {
    if (this.channel !== null || typeof BroadcastChannel === 'undefined') return;
    this.channel = new BroadcastChannel(name);
    this.channel.onmessage = ({ data }: MessageEvent<unknown>) => {
      if (data === LEAVING_WORD) this.sessionEnd.leave();
      else if (data === ENDED_WORD) this.heardEnd.next();
    };
  }

  sayLeaving(): void {
    this.channel?.postMessage(LEAVING_WORD);
  }

  sayEnded(): void {
    this.channel?.postMessage(ENDED_WORD);
  }
}
