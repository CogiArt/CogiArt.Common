// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Lets the windows of one app at one address in one browser tell each other about a sign-out and the next sign-in. Three fixed words are
 * all that goes between them: the person signs out (secret values leave the other pages too), the session has ended, and a new one is there. Only an app that names its channel
 * takes part. An end that is heard is never passed on. A window that was signed out and reads the new session after
 * hearing of it says so once more; it is signed in from then on and has nothing to add, so the windows come to rest.
 * @param open - Takes part from now on, under the name all windows of the app share; a second call changes nothing
 * @param sayLeaving - The person signs out here; the server has not answered yet
 * @param sayEnded - The server has confirmed the end of the session
 * @param ended - Another window has said so
 * @param saySignedIn - This window was signed out and has learned of a new session, or came back from the house with one
 * @param signedIn - Another window has said so; only the server knows whether it is still true
 * @param shownByHost - True while KcShellSignOutService has a host that shows the end in this window
 */
import { DestroyRef, inject, Injectable } from '@angular/core';
import { Observable, Subject } from 'rxjs';
import { KcSessionEndService } from '../../core';

const LEAVING_WORD = 'leaving';
const ENDED_WORD = 'signed-out';
const SIGNED_IN_WORD = 'signed-in';

@Injectable({ providedIn: 'root' })
export class KcSignOutWindowsService {
  private readonly sessionEnd = inject(KcSessionEndService);
  private readonly heardEnd = new Subject<void>();
  private readonly heardSignIn = new Subject<void>();
  private channel: BroadcastChannel | null = null;

  readonly ended: Observable<void> = this.heardEnd.asObservable();
  readonly signedIn: Observable<void> = this.heardSignIn.asObservable();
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
      else if (data === SIGNED_IN_WORD) this.heardSignIn.next();
    };
  }

  sayLeaving(): void {
    this.channel?.postMessage(LEAVING_WORD);
  }

  sayEnded(): void {
    this.channel?.postMessage(ENDED_WORD);
  }

  saySignedIn(): void {
    this.channel?.postMessage(SIGNED_IN_WORD);
  }
}
