// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Stand-in for the house's page /allow, only as far as the walk through the sign-in needs it (npm run house-way-walk): it takes the
 * request from its address, offers to allow it (and, for a proof, to refuse it), and leaves for the return page with the answer. The real page is the
 * house's own.
 */
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { TranslateModule } from '@ngx-translate/core';
import { KC_HOUSE_MAY_NOT_ALLOW_KEY, KcHouseWayService } from '@cogiart/common/house-way';
import { expireDemoHouseRequest } from './demo-house-clock';

@Component({
  selector: 'demo-house-page',
  imports: [TranslateModule],
  template: `
      <section class="card">
        <div class="card-body">
          <h3 class="container-header">House (stand-in)</h3>
          <p role="status">{{ answer() }}</p>
          @if (way.shown(); as shown) {
            <p id="demo-house-question">An app asks to sign in ({{ shown.kind }}).</p>
            @if (way.mayAllow()) {
              <button type="button" class="btn btn-primary" id="demo-house-allow" (click)="allow()">Allow</button>
            } @else {
              <p id="demo-house-may-not">{{ mayNotKey | translate }}</p>
            }
            @if (shown.kind === 'fresh') {
              <button type="button" class="btn btn-secondary" id="demo-house-refuse" (click)="refuse()">That was not me</button>
            }
            <button type="button" class="btn btn-link" id="demo-house-expire" (click)="expire()">Let the five minutes pass</button>
          } @else if (way.expired()) {
            <p id="demo-house-expired">This request has expired. Start again in the app.</p>
          } @else {
            <p id="demo-house-none">There is no request.</p>
          }
        </div>
      </section>
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class DemoHousePageComponent {
  protected readonly way = inject(KcHouseWayService);
  protected readonly answer = signal('');
  protected readonly mayNotKey = KC_HOUSE_MAY_NOT_ALLOW_KEY;
  protected readonly expire = expireDemoHouseRequest;

  constructor() {
    this.way.takeFromAddress();
  }

  protected allow(): void {
    const asked = this.way.shown()?.kind === 'fresh' ? this.way.approveFresh() : this.way.approve();
    asked.then(
      (answer) => {
        this.answer.set(answer.status);
        this.way.leave(answer);
      },
      () => this.answer.set('failed'),
    );
  }

  protected refuse(): void {
    this.way.refuse().then(
      () => this.way.leave('refused'),
      () => this.answer.set('failed'),
    );
  }
}
