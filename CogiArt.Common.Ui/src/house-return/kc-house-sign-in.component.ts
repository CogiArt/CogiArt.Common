// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The button that leads to the house from a plain browser, in the place of a password: it says where it leads, and only a click
 * starts, once the app's server has named the house. Where the app is open under another host name than the one the house knows,
 * the click moves there first and takes the return target along. Shown where the
 * app signs in at the house and the page runs in a plain browser; inside the client shell a click does nothing.
 */
import { DOCUMENT } from '@angular/common';
import { ChangeDetectionStrategy, Component, DestroyRef, inject, OnInit, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { TranslateModule } from '@ngx-translate/core';
import { finalize } from 'rxjs';
import { kcHouseTextKey } from '../auth/shared/house-text-key.helper';
import { KcShellHostService } from '../core';
import { parseKcHouseOrigin } from '../house-way/kc-house-origin.helper';
import { DataHouseReturnService } from './data-house-return.service';
import { KC_HOUSE_UNREACHABLE_KEY, kcHouseFailureKey } from './kc-house-failure.helper';
import { KcHouseSource } from './kc-house-source.interface';
import { kcHouseStartAddress } from './kc-house-start-address.helper';
import { forgetKcHouseWanted, keepKcHouseWanted, kcHouseReturnQuery, kcHouseReturnTarget } from './kc-house-wanted-page.helper';

@Component({
  selector: 'kc-house-sign-in',
  imports: [TranslateModule],
  template: `
    @let house = source()?.name ?? ('auth.house.name' | translate);
    <p>{{ textKey('auth.house.going', source()?.name) | translate: { name: house } }}</p>
    <p>{{ 'auth.house.already' | translate }}</p>
    <div role="alert">
      @if (problem(); as key) {
        <p>{{ textKey(key, source()?.name) | translate: { name: house } }}</p>
      }
    </div>
    @if (sourceFailed()) {
      <button type="button" class="btn btn-link" id="kc-house-reload" (click)="load()">{{ 'auth.house.retry' | translate }}</button>
    }
    <button type="button" class="btn btn-primary" id="kc-house-sign-in" [disabled]="busy() || source() === null" (click)="signIn()">
      {{ 'auth.sign-in.submit' | translate }}
    </button>
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class KcHouseSignInComponent implements OnInit {
  protected readonly textKey = kcHouseTextKey;
  private readonly data = inject(DataHouseReturnService);
  private readonly view = inject(DOCUMENT).defaultView;
  private readonly destroyRef = inject(DestroyRef);
  private readonly hosted = inject(KcShellHostService).isHosted();

  protected readonly source = signal<KcHouseSource | null>(null);
  protected readonly problem = signal<string | null>(null);
  protected readonly busy = signal(false);
  protected readonly sourceFailed = signal(false);

  ngOnInit(): void {
    this.load();
  }

  protected load(): void {
    this.sourceFailed.set(false);
    this.problem.set(null);
    this.data
      .source()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (source) => this.source.set(source),
        error: () => {
          this.sourceFailed.set(true);
          this.problem.set(KC_HOUSE_UNREACHABLE_KEY);
        },
      });
  }

  protected signIn(): void {
    const location = this.view?.location;
    const source = this.source();
    if (location === undefined || source === null || this.hosted || this.busy()) return;
    const known = parseKcHouseOrigin(source.returnOrigin);
    const wanted = kcHouseReturnTarget(location);
    if (known !== null && location.origin !== known) {
      location.assign(`${known}${location.pathname}${kcHouseReturnQuery(wanted)}`);
      return;
    }
    keepKcHouseWanted(wanted);
    this.busy.set(true);
    this.problem.set(null);
    this.data
      .start()
      .pipe(
        finalize(() => this.busy.set(false)),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe({
        next: (start) => {
          const address = kcHouseStartAddress(start);
          if (address === null) this.fail(KC_HOUSE_UNREACHABLE_KEY);
          else location.assign(address);
        },
        error: (error: unknown) => this.fail(kcHouseFailureKey(error)),
      });
  }

  private fail(key: string): void {
    forgetKcHouseWanted();
    this.problem.set(key);
  }
}
