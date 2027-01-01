// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The page of one confirmation, in a window of its own on the app's address: title and text come from the app's server and are shown
 * as plain text, with yes and cancel. A yes needs no password; it counts only after the page has been in front for a moment
 * (KcConfirmFrontService) and stands for exactly the content shown. The owner's stored theme and language are shown first, only shown
 * and never written, and the server is told the language of the page. What is technical stands in a field of its own under «Details», apart from the text. Cancelling only closes the window. Unknown or settled: a fixed
 * text. Signed out: the page goes to the app's sign-in (KC_CONFIRM_SIGN_IN_PAGE), which leads back to the same confirmation in the
 * same kind of window; nobody is signed in without the person's own act there, and the yes stays a separate one. Without a sign-in
 * page, or when still signed out on the way back, a fixed text. A client window is asked for room for the sign-in first. The app puts
 * the page on the route KC_CONFIRM_PAGE_PATH, outside its frame, without a guard, exempt from any move of signed-out pages to the
 * sign-in, and takes the way back (kcConfirmIsReturnAddress) as a return address.
 * Where the client's address asks for it (head=1), the page has a head with title and cross in every state, Escape does what the
 * cross does, and every height it tells carries head=1. While the yes is on its way, closing is off for ten seconds; closed after
 * that, the page claims nothing and the client hears a given-up end. A read that takes too long counts as failed.
 */
import { DOCUMENT } from '@angular/common';
import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { afterNextRender, ChangeDetectionStrategy, Component, computed, DestroyRef, ElementRef, inject, OnInit, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { TranslateModule } from '@ngx-translate/core';
import { catchError, map, of, timeout } from 'rxjs';
import { DataPreferencesService } from '../appearance/data-preferences.service';
import { KC_API_BASE, KcKeepPageService, KcRefuseHeldKeyDirective } from '../core';
import { LanguageService } from '../language';
import { THEME_OPTIONS, ThemeService } from '../theme';
import { kcConfirmAddress, kcConfirmSignInAddress } from './kc-confirm-address.helper';
import { KcConfirmContent } from './kc-confirm-content.interface';
import { KcConfirmFrontService } from './kc-confirm-front.service';
import { KC_CONFIRM_SIGN_IN_PAGE } from './kc-confirm-sign-in-page.token';
import {
  KC_CONFIRM_API_PATH,
  KC_CONFIRM_HEAD_PARAMETER,
  KC_CONFIRM_HEAD_VALUE,
  KC_CONFIRM_LANGUAGE_HEADER,
  KC_CONFIRM_LOAD_LIMIT_MS,
  KC_CONFIRM_STUCK_MS,
  KC_CONFIRM_SIGN_IN_HEIGHT,
  KC_CONFIRM_SIGN_IN_WAIT_MS,
  KC_SHELL_CONFIRM_END_PATH,
  KC_SHELL_CONFIRM_HEIGHT_PATH,
} from './kc-confirm.constants';

const GONE_KEY = 'confirm.gone';
const OWN_HEAD_QUERY = `&${KC_CONFIRM_HEAD_PARAMETER}=${KC_CONFIRM_HEAD_VALUE}`;
const CHANGED_STATUS = 409;
const SIGNED_OUT_KEY = 'confirm.signed-out';
const FIXED_TEXTS: Readonly<Record<number, string>> = { 401: SIGNED_OUT_KEY, 403: 'confirm.not-allowed', 404: GONE_KEY, 503: 'confirm.unavailable' };

@Component({
  selector: 'kc-confirm-page',
  imports: [KcRefuseHeldKeyDirective, TranslateModule],
  providers: [KcConfirmFrontService],
  template: `
    <main>
      @if (ownHead) {
        <header class="head" kcRefuseHeldKey>
          <h1>{{ content()?.title ?? ('confirm.title' | translate) }}</h1>
          <button type="button" class="btn btn-secondary" id="kc-confirm-x" [disabled]="locked()" [attr.aria-label]="'confirm.close' | translate" (click)="close()">&times;</button>
        </header>
      }
      @if (content(); as shown) {
        @if (!ownHead) {
          <h1>{{ shown.title }}</h1>
        }
        <p class="text">{{ shown.text }}</p>
        @if (shown.details) {
          <details class="details" [open]="shown.detailsOpen === true">
            <summary>{{ 'confirm.details' | translate }}</summary>
            <p class="text">{{ shown.details }}</p>
          </details>
        }
      }
      <div role="status">
        @if (notice(); as key) {
          <p>{{ key | translate }}</p>
        }
      </div>
      <div class="actions" kcRefuseHeldKey>
        @if (content() !== null) {
          <button type="button" class="btn btn-primary" id="kc-confirm-yes" [disabled]="!mayConfirm()" (click)="confirm()">
            {{ 'confirm.yes' | translate }}
          </button>
          <button type="button" class="btn btn-secondary" id="kc-confirm-cancel" [disabled]="locked()" (click)="close()">
            {{ 'confirm.cancel' | translate }}
          </button>
        } @else if (!left() && !busy()) {
          <button type="button" class="btn btn-secondary" id="kc-confirm-close" (click)="close()">{{ 'confirm.close' | translate }}</button>
        }
      </div>
    </main>
  `,
  styleUrl: './kc-confirm-page.component.scss',
  host: { '(document:keydown.escape)': 'escape()' },
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class KcConfirmPageComponent implements OnInit {
  private readonly http = inject(HttpClient);
  private readonly keptPage = inject(KcKeepPageService);
  private readonly preferences = inject(DataPreferencesService);
  private readonly themes = inject(ThemeService);
  private readonly languages = inject(LanguageService);
  private readonly front = inject(KcConfirmFrontService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly view = inject(DOCUMENT).defaultView;
  private readonly address = kcConfirmAddress(this.view);
  private readonly signInAddress = kcConfirmSignInAddress(this.view, inject(KC_CONFIRM_SIGN_IN_PAGE));
  private readonly url = `${inject(KC_API_BASE)}${KC_CONFIRM_API_PATH}${this.address.ref}`;

  private leaving = false;
  private stuck: ReturnType<typeof setTimeout> | undefined;
  protected readonly ownHead = this.address.ownHead;
  private readonly sending = signal(false);
  private readonly overdue = signal(false);
  protected readonly locked = computed(() => this.sending() && !this.overdue());

  protected readonly content = signal<KcConfirmContent | null>(null);
  protected readonly notice = signal<string | null>('confirm.loading');
  protected readonly busy = signal(true);
  protected readonly left = signal(false);
  protected readonly mayConfirm = computed(() => this.front.ready() && !this.busy());

  constructor() {
    afterNextRender(() => this.followHeight());
    this.destroyRef.onDestroy(() => clearTimeout(this.stuck));
  }

  ngOnInit(): void {
    if (this.address.ref === null) this.stop(GONE_KEY);
    else this.showPreferences();
  }

  protected confirm(): void {
    const shown = this.content();
    if (shown === null || !this.mayConfirm() || !this.front.inFront()) return;
    this.busy.set(true);
    this.sending.set(true);
    this.stuck = setTimeout(() => this.overdue.set(true), KC_CONFIRM_STUCK_MS);
    this.http
      .post(this.url, { tag: shown.tag }, { headers: this.headers() })
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => {
          if (!this.left()) this.leave('done');
        },
        error: (error: unknown) => {
          // Closed while it was on its way: the page has said it does not know.
          if (this.left()) return;
          this.settled();
          const status = error instanceof HttpErrorResponse ? error.status : 0;
          if (status === CHANGED_STATUS) this.load('confirm.changed');
          else this.stop(FIXED_TEXTS[status] ?? 'confirm.unsure');
        },
      });
  }

  protected escape(): void {
    if (this.ownHead && !this.locked()) this.close();
  }

  protected close(): void {
    if (!this.left()) this.leave('cancelled', this.sending() ? 'confirm.unsure' : 'confirm.closed');
    else if (this.address.windowId === null) this.view?.close();
  }

  private settled(): void {
    clearTimeout(this.stuck);
    this.sending.set(false);
    this.overdue.set(false);
  }

  private leave(status: 'done' | 'cancelled', given = 'confirm.closed'): void {
    this.settled();
    this.content.set(null);
    this.busy.set(false);
    this.left.set(true);
    this.notice.set(status === 'done' ? 'confirm.done' : given);
    if (this.address.windowId === null) this.view?.close();
    else this.tellClient(`${KC_SHELL_CONFIRM_END_PATH}?id=${this.address.windowId}&status=${status}`);
  }

  private showPreferences(): void {
    this.preferences
      .get()
      .pipe(
        timeout({ first: KC_CONFIRM_LOAD_LIMIT_MS }),
        map((stored) => ({ theme: THEME_OPTIONS.find(({ value }) => value === stored.theme)?.value, language: this.languages.supported(stored.language) })),
        catchError(() => of({ theme: undefined, language: undefined })),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe(({ theme, language }) => {
        if (this.left()) return;
        if (theme !== undefined) this.themes.setTheme(theme);
        if (language !== undefined) this.languages.setLanguage(language);
        this.load(null);
      });
  }

  private headers(): Record<string, string> {
    return { [KC_CONFIRM_LANGUAGE_HEADER]: this.languages.language() };
  }

  private load(notice: string | null): void {
    this.busy.set(true);
    this.http
      .get<KcConfirmContent>(this.url, { headers: this.headers() })
      .pipe(timeout({ first: KC_CONFIRM_LOAD_LIMIT_MS }), takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (content) => {
          if (this.left()) return;
          this.content.set(content);
          this.notice.set(notice);
          this.busy.set(false);
          this.front.restart();
        },
        error: (error: unknown) => {
          if (!this.left()) this.stop((error instanceof HttpErrorResponse ? FIXED_TEXTS[error.status] : undefined) ?? 'confirm.failed');
        },
      });
  }

  private stop(key: string): void {
    this.content.set(null);
    this.busy.set(false);
    this.notice.set(key);
    if (key === SIGNED_OUT_KEY && this.signInAddress !== null) this.goToSignIn(this.signInAddress);
  }

  private goToSignIn(signIn: string): void {
    const go = (): void => this.keptPage.run(() => this.view?.location.assign(signIn));
    const id = this.address.windowId;
    if (id === null) {
      go();
      return;
    }
    this.leaving = true;
    this.tellHeight(id, KC_CONFIRM_SIGN_IN_HEIGHT);
    const timer = setTimeout(() => {
      if (!this.left()) go();
    }, KC_CONFIRM_SIGN_IN_WAIT_MS);
    this.destroyRef.onDestroy(() => clearTimeout(timer));
  }

  private tellHeight(id: string, height: number): void {
    this.tellClient(`${KC_SHELL_CONFIRM_HEIGHT_PATH}?id=${id}&px=${height}${this.ownHead ? OWN_HEAD_QUERY : ''}`);
  }

  // The address alone says that the client opened this window; it cancels the load and reads the address.
  private tellClient(path: string): void {
    this.keptPage.run(() => this.view?.location.assign(path));
  }

  private followHeight(): void {
    const id = this.address.windowId;
    if (id === null || typeof ResizeObserver === 'undefined') return;
    let told = 0;
    const measure = (): void => {
      const height = Math.ceil(this.host.nativeElement.getBoundingClientRect().height);
      if (height === told || this.left() || this.leaving) return;
      told = height;
      this.tellHeight(id, height);
    };
    // The client shows its own title bar where it hears no height in time.
    measure();
    const observer = new ResizeObserver(measure);
    observer.observe(this.host.nativeElement);
    this.destroyRef.onDestroy(() => observer.disconnect());
  }
}
