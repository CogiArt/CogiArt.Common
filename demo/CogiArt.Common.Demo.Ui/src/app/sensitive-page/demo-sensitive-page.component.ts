// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * A step that needs a fresh sign-in, for the walks through the proof at the house (npm run house-way-walk and
 * house-way-real-walk): it calls a route of the demo, shows the library's step-up where the answer asks for it, which leads to the
 * house where the app has no password, and calls again after the proof. A 401 means signed out, also at the house: to the sign-in.
 */
import { HttpClient } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { TranslateModule } from '@ngx-translate/core';
import { authFailure, KcStepUpFormComponent } from '@cogiart/common/auth';
import { HttpStatus, KC_API_BASE, statusOf } from '@cogiart/common/core';

@Component({
  selector: 'demo-sensitive-page',
  imports: [TranslateModule, KcStepUpFormComponent],
  template: `
    <section class="card">
      <div class="card-body">
        <h3 class="container-header">Sensitive step (demo)</h3>
        <p role="status" id="demo-sensitive-result">{{ done() ? 'Done.' : '' }}</p>
        @if (problem(); as key) {
          <p role="alert">{{ key | translate }}</p>
        }
        <button type="button" class="btn btn-primary" id="demo-sensitive" (click)="run()">Do the sensitive step</button>
        @if (proofNeeded()) {
          <kc-step-up-form (confirmed)="run()" />
        }
      </div>
    </section>
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class DemoSensitivePageComponent {
  private readonly http = inject(HttpClient);
  private readonly apiBase = inject(KC_API_BASE);
  private readonly router = inject(Router);
  protected readonly done = signal(false);
  protected readonly problem = signal<string | null>(null);
  protected readonly proofNeeded = signal(false);

  protected run(): void {
    this.done.set(false);
    this.problem.set(null);
    this.http.post<void>(`${this.apiBase}/demo/sensitive`, null).subscribe({
      next: () => {
        this.proofNeeded.set(false);
        this.done.set(true);
      },
      error: (error: unknown) => {
        if (statusOf(error) === HttpStatus.UNAUTHORIZED) {
          void this.router.navigateByUrl('/');
          return;
        }
        const failure = authFailure(error);
        this.proofNeeded.set(failure.freshSignInRequired);
        this.problem.set(failure.errorKey);
      },
    });
  }
}
