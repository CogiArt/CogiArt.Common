// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The hidden page of the house that answers the silent sign-in of the other apps (contract 2, sections 8 and 9). With a session
 * it tells the shell that it is ready, listens and starts answering; without one it leaves its route, which the shell reads as
 * signed out. It shows nothing.
 * @param signedIn - Whether the person is signed in to the house; null while that is not known
 * @param signedOutPath - Route to go to without a session
 */
import { ChangeDetectionStrategy, Component, effect, inject, input, untracked } from '@angular/core';
import { Router } from '@angular/router';
import { KC_SHELL_READY_PATH, KcShellBridgeService } from '../../core';
import { KcSignInAnswerService } from './kc-sign-in-answer.service';

@Component({
  selector: 'kc-house-bar',
  template: '',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class KcHouseBarComponent {
  private readonly router = inject(Router);
  private readonly bridge = inject(KcShellBridgeService);
  private readonly answering = inject(KcSignInAnswerService);
  private ready = false;

  readonly signedIn = input.required<boolean | null>();
  readonly signedOutPath = input.required<string>();

  constructor() {
    effect(() => {
      const signedIn = this.signedIn();
      const path = this.signedOutPath();
      untracked(() => {
        if (signedIn === false) void this.router.navigateByUrl(path);
        else if (signedIn === true) this.announce();
      });
    });
  }

  private announce(): void {
    if (this.ready) return;
    this.ready = true;
    this.bridge.signal(KC_SHELL_READY_PATH);
    this.bridge.start();
    this.answering.start(true);
  }
}
