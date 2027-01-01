// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The page /from-house of every app. It reads its fragment and removes it from address and router before anything else. After a
 * sign-in it finishes at the app's server, loads the session state, tells the app's other windows and goes to the page the owner wanted; after a proof it tells
 * the waiting dialog and closes. Opened by the link of a proof dialog, it asks who waits for its value, and goes on by itself with a
 * yes within three seconds, else by a click. Inside the client shell it starts no proof. The app puts no guard and no resolver on this route that moves the page before that. The
 * release is held only here and never stored or logged. An emergency link is only used after a click, because programs that show
 * previews open links by themselves; until then the page says what the link gives. A fragment that arrives later on the open page is removed unread.
 * Where a sign-in or a proof is no longer valid, a plain browser gets a button, and nothing starts without its click: it starts the
 * proof anew while the app's session lives, else the sign-in at the house, and the kept page stays.
 */
import { DOCUMENT } from '@angular/common';
import { ChangeDetectionStrategy, Component, DestroyRef, inject, OnInit, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NavigationEnd, Router } from '@angular/router';
import { TranslateModule } from '@ngx-translate/core';
import { filter, Observable, switchMap, tap } from 'rxjs';
import { kcHouseTextKey } from '../auth/shared/house-text-key.helper';
import { KcSignOutWindowsService } from '../auth/linked-sign-in/kc-sign-out-windows.service';
import { SessionStateService } from '../auth/shared/session-state.service';
import { HttpStatus, KcShellHostService, statusOf } from '../core';
import { KcKeptSignOutService } from '../core/session/kc-kept-sign-out.service';
import { KC_HOUSE_RETURN_PATH } from '../house-way/kc-house.constants';
import { parseKcHouseOrigin } from '../house-way/kc-house-origin.helper';
import { kcTakeFragment } from '../house-way/kc-take-fragment.helper';
import { DataHouseReturnService } from './data-house-return.service';
import { kcHouseAttemptId } from './kc-house-attempt-id.helper';
import { KcHouseChannel } from './kc-house-channel.interface';
import { KC_HOUSE_CHANNEL } from './kc-house-channel.token';
import { KC_HOUSE_START_AGAIN_KEY, KC_HOUSE_UNREACHABLE_KEY, kcHouseFailureKey } from './kc-house-failure.helper';
import { kcHouseReturnOf } from './kc-house-return.helper';
import { KcHouseReturn } from './kc-house-return.type';
import { KcHouseStart } from './kc-house-start.interface';
import { kcHouseStartAddress } from './kc-house-start-address.helper';
import { forgetKcHouseWanted, takeKcHouseWanted } from './kc-house-wanted-page.helper';

const YES_WAIT_MS = 3000;

type Action = 'back' | 'retry' | 'open' | 'continue' | 'again' | null;

@Component({
  selector: 'kc-house-return',
  imports: [TranslateModule],
  template: `
    @let house = name() ?? ('auth.house.name' | translate);
    <section class="card">
      <div class="card-body">
        <p role="status">{{ textKey(text(), name()) | translate: { name: house } }}</p>
        @if (action() !== null) {
          <div class="actions">
            @if (action() === 'retry') {
              <button type="button" class="btn btn-primary" id="kc-house-retry" (click)="retry()">{{ 'auth.house.retry' | translate }}</button>
            }
            @if (action() === 'open') {
              <button type="button" class="btn btn-primary" id="kc-house-open" (click)="open()">{{ 'auth.once.open' | translate }}</button>
            }
            @if (action() === 'continue') {
              <button type="button" class="btn btn-primary" id="kc-house-continue" (click)="proceed()">
                {{ 'auth.house.continue' | translate: { name: house } }}
              </button>
            }
            @if (action() === 'again') {
              <button type="button" class="btn btn-primary" id="kc-house-again" (click)="again()">{{ 'auth.house.again' | translate }}</button>
            }
            <a href="/" id="kc-house-back">{{ 'auth.house.back' | translate }}</a>
          </div>
        }
      </div>
    </section>
  `,
  styleUrl: './kc-house-return.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class KcHouseReturnComponent implements OnInit {
  protected readonly textKey = kcHouseTextKey;
  private readonly data = inject(DataHouseReturnService);
  private readonly session = inject(SessionStateService);
  private readonly windows = inject(KcSignOutWindowsService);
  private readonly kept = inject(KcKeptSignOutService);
  private readonly router = inject(Router);
  private readonly view = inject(DOCUMENT).defaultView;
  private readonly openChannel = inject(KC_HOUSE_CHANNEL);
  private readonly destroyRef = inject(DestroyRef);
  private readonly hosted = inject(KcShellHostService).isHosted();
  private readonly arrived: KcHouseReturn | null;
  private channel: KcHouseChannel | null = null;
  private timer: ReturnType<typeof setTimeout> | undefined;
  private awaitingYes = false;
  private opening = false;
  private returnOrigin: string | null = null;

  protected readonly name = signal<string | null>(null);
  protected readonly text = signal('auth.house.working');
  /** Null while working or done; otherwise the way on beside the link back. */
  protected readonly action = signal<Action>(null);

  constructor() {
    this.arrived = kcHouseReturnOf(this.view === null ? '' : kcTakeFragment(this.view, this.router));
    this.router.events
      .pipe(
        filter((event) => event instanceof NavigationEnd),
        takeUntilDestroyed(),
      )
      .subscribe(() => {
        const view = this.view;
        if (view === null || view.location.hash === '' || view.location.pathname !== KC_HOUSE_RETURN_PATH) return;
        // The router still counts this navigation as running while it announces its end.
        queueMicrotask(() => kcTakeFragment(view, this.router));
      });
    this.destroyRef.onDestroy(() => {
      clearTimeout(this.timer);
      this.channel?.close();
    });
  }

  ngOnInit(): void {
    if (this.arrived?.way === 'once') {
      this.show('auth.once.about', 'open');
      return;
    }
    this.data
      .source()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (source) => {
          this.name.set(source.name);
          this.returnOrigin = source.returnOrigin ?? null;
        },
        error: () => this.name.set(null),
      });
    if (this.arrived === null) this.giveUp(KC_HOUSE_START_AGAIN_KEY);
    else if (this.arrived.way === 'refused') this.giveUp('auth.house.refused');
    else if (this.arrived.way === 'proof') this.beginProof(this.arrived.value);
    else this.retry();
  }

  protected retry(): void {
    const back = this.arrived;
    if (back?.way === 'once') this.open();
    if (back?.way !== 'back') return;
    this.show('auth.house.working', null);
    this.data
      .finish(back.attemptId, back.release)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (answer) => (answer?.kind === 'fresh' ? this.proofDone(back.attemptId) : this.goOn()),
        error: (error: unknown) => {
          const key = kcHouseFailureKey(error);
          if (key === KC_HOUSE_UNREACHABLE_KEY) this.show(key, 'retry');
          else this.giveUp(back.restricted && key === KC_HOUSE_START_AGAIN_KEY ? 'auth.house.restricted' : key);
        },
      });
  }

  protected open(): void {
    const link = this.arrived;
    if (link?.way !== 'once' || this.opening) return;
    this.opening = true;
    this.show('auth.house.working', null);
    this.data
      .useOnce(link.value)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => this.goOn(),
        error: (error: unknown) => {
          this.opening = false;
          const status = statusOf(error);
          if (status === HttpStatus.CONFLICT || status === HttpStatus.BAD_REQUEST) this.giveUp('auth.once.invalid');
          else this.show(status === HttpStatus.TOO_MANY_REQUESTS ? 'auth.house.too-many' : 'auth.once.failed', 'retry');
        },
      });
  }

  protected proceed(): void {
    const proof = this.arrived;
    if (proof?.way !== 'proof' || this.hosted) return;
    this.awaitingYes = false;
    clearTimeout(this.timer);
    this.show('auth.house.working', null);
    this.leave(this.data.freshStart(), 'continue', proof.value);
  }

  /** A living session needs a new proof, without one the owner signs in; the session state says which. No waiting dialog is told: it repeats only by click. */
  protected again(): void {
    if (this.action() !== 'again') return;
    this.show('auth.house.working', null);
    this.session
      .load()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe((state) => {
        if (state === null) this.show(KC_HOUSE_UNREACHABLE_KEY, 'again');
        else if (state.state === 'SignedIn') this.leave(this.data.freshStart(), 'again', null);
        else this.signInAtHouse();
      });
  }

  /**
   * The sign-in belongs to the host name the house knows, and the kept page to this one: the browser opens that page there,
   * and the app names it as the return target itself.
   */
  private signInAtHouse(): void {
    const location = this.view?.location;
    const known = parseKcHouseOrigin(this.returnOrigin);
    if (location !== undefined && known !== null && location.origin !== known) {
      location.replace(`${known}${takeKcHouseWanted()}`);
      return;
    }
    this.leave(this.data.start(), 'again', null);
  }

  /** Goes to the house; a tab that waits for this value learns the new attempt first. */
  private leave(start$: Observable<KcHouseStart>, onUnreachable: 'continue' | 'again', value: string | null): void {
    start$.pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: (start) => {
        const address = kcHouseStartAddress(start);
        if (address === null) {
          this.show(KC_HOUSE_UNREACHABLE_KEY, onUnreachable);
          return;
        }
        if (value !== null) this.channel?.postMessage({ type: 'started', value, attemptId: kcHouseAttemptId(start.attemptId) });
        this.view?.location.replace(address);
      },
      error: (error: unknown) => {
        const key = kcHouseFailureKey(error);
        if (key === KC_HOUSE_UNREACHABLE_KEY) this.show(key, onUnreachable);
        else this.show(key, this.wayOn(key));
      },
    });
  }

  private beginProof(value: string | null): void {
    if (this.hosted) this.giveUp(KC_HOUSE_START_AGAIN_KEY);
    else if (value === null) this.show('auth.house.going', 'continue');
    else this.askWhoWaits(value);
  }

  private askWhoWaits(value: string): void {
    this.awaitingYes = true;
    this.channel = this.openChannel();
    this.channel.listen(({ data }) => {
      const message = data as { type?: unknown; value?: unknown } | null;
      if (this.awaitingYes && message?.type === 'yes' && message.value === value) this.proceed();
    });
    this.channel.postMessage({ type: 'who', value });
    this.timer = setTimeout(() => {
      this.awaitingYes = false;
      this.show('auth.house.going', 'continue');
    }, YES_WAIT_MS);
  }

  private proofDone(attemptId: string): void {
    this.channel = this.openChannel();
    this.channel.postMessage({ type: 'fresh', attemptId });
    this.show('auth.house.done', null);
    this.view?.close();
  }

  /** This document knew no state before, so the session state neither tells other windows of the new session nor forgets a sign-out: this page does. */
  private goOn(): void {
    this.session
      .load()
      .pipe(
        tap((state) => {
          if (state?.state !== 'SignedIn') return;
          this.windows.saySignedIn();
          this.kept.forget();
        }),
        switchMap(() => this.router.navigateByUrl(takeKcHouseWanted(), { replaceUrl: true })),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe();
  }

  private giveUp(key: string): void {
    if (key !== KC_HOUSE_START_AGAIN_KEY) forgetKcHouseWanted();
    this.show(key, this.wayOn(key));
  }

  /** Inside the client shell a click could start nothing. */
  private wayOn(key: string): Action {
    return key === KC_HOUSE_START_AGAIN_KEY && !this.hosted ? 'again' : 'back';
  }

  private show(key: string, action: Action): void {
    this.text.set(key);
    this.action.set(action);
  }
}
