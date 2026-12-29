// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The open security notices of the owner, for the top of the page after the sign-in: what happened, the name in quotation marks and as
 * plain text (it comes from outside and is not proven), when (today as "today" with the time) and what to do when it was not the
 * owner, as one short paragraph, with a way straight to the card that deals with it where the app names it (KC_OWNER_NOTICE_PLACES).
 * A notice never goes by itself: one button marks exactly the notices on screen as seen; older ones follow. A restricted session
 * (recovery code) has no such button. Without an open notice nothing is shown. Inside a frame around several apps no app may put a
 * warning away: there it leads to the app's own page, or, where the app names its server (windowAt), to a small window of its own,
 * and goes once it was marked as seen there. In that window (inWindow) the notices are listed without ways elsewhere, the button
 * below them works only after a second and once every entry has been in sight, a held key does nothing, and nothing is read anew, so it marks what the window showed; one that arrives or is renewed
 * meanwhile has an id of its own and stays open.
 */
import { DOCUMENT } from '@angular/common';
import { afterRenderEffect, ChangeDetectionStrategy, Component, DestroyRef, effect, ElementRef, inject, OnInit, signal, input, output } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { TranslateModule } from '@ngx-translate/core';
import { errorKeyOfLoad, injectErrorHandledByApp, KC_NOTIFIER, KcSessionRestrictionService, KcTimestampPipe, LoadedResource, toLoadAnswer } from '../../core';
import { LanguageService } from '../../language';
import { DataAuthService } from '../shared/data-auth.service';
import { KcElsewhereService } from '../../frame/outside/kc-elsewhere.service';
import { KcOwnPageNoteComponent } from '../../frame/own-page/kc-own-page-note.component';
import { KcOwnerNoticePlace } from '../shared/kc-owner-notice-place.interface';
import { KC_FRAME_OUTSIDE } from '../../frame/outside/kc-frame-outside.token';
import { KcRefuseHeldKeyDirective } from '../../core/refuse-held-key/kc-refuse-held-key.directive';
import { KC_CONFIRM_ARM_MS } from '../../confirm/kc-confirm.constants';
import { KC_NOTICES_WINDOW_STEP } from './kc-owner-notices-window-step.constants';
import { KC_OWNER_NOTICE_PLACES } from '../shared/kc-owner-notice-places.token';
import { OWNER_NOTICE_KEYS, OWNER_NOTICE_OTHER_KEYS } from '../shared/owner-notice-keys.constants';
import { OwnerNoticeKeys } from '../shared/owner-notice-keys.interface';
import { OwnerNotices } from '../shared/owner-notices.interface';

@Component({
  selector: 'kc-owner-notices',
  imports: [TranslateModule, KcRefuseHeldKeyDirective, KcOwnPageNoteComponent, KcTimestampPipe, RouterLink],
  templateUrl: './kc-owner-notices.component.html',
  styleUrl: './kc-owner-notices.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class KcOwnerNoticesComponent implements OnInit {
  private readonly api = inject(DataAuthService);
  private readonly notifier = inject(KC_NOTIFIER);
  private readonly handledByApp = injectErrorHandledByApp();
  private readonly destroyRef = inject(DestroyRef);
  private readonly resource = new LoadedResource<OwnerNotices | null>((quiet) => this.api.notices(quiet), null, this.destroyRef);
  protected readonly open = this.resource.value;
  protected readonly errorKey = this.resource.errorKey;
  protected readonly restricted = inject(KcSessionRestrictionService).restricted;
  protected readonly language = inject(LanguageService).language;
  protected readonly busy = signal(false);
  private readonly elsewhere = inject(KcElsewhereService);
  protected readonly inFrame = this.elsewhere.inFrame;
  private readonly places = inject(KC_OWNER_NOTICE_PLACES, { optional: true });

  /** The server whose small window marks the notices as read inside a frame; without it the frame leads to the own page. */
  readonly windowAt = input<string | null>(null);
  /** This is the small window of the notices. */
  readonly inWindow = input(false);
  protected readonly armed = signal(false);
  private armTimer: ReturnType<typeof setTimeout> | undefined;
  /** Every entry of the window has been in sight. */
  protected readonly allSeen = signal(false);
  private readonly sighted = new Set<Element>();
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;
  /** The shown notices were marked as read; the window of this step closes on it. */
  readonly marked = output<void>();
  private readonly outside = inject(KC_FRAME_OUTSIDE, { optional: true });

  constructor() {
    this.destroyRef.onDestroy(() => clearTimeout(this.armTimer));
    effect(() => {
      if (this.armTimer !== undefined || !this.inWindow() || (this.open()?.notices.length ?? 0) === 0) return;
      this.armTimer = setTimeout(() => this.armed.set(true), KC_CONFIRM_ARM_MS);
    });
    afterRenderEffect(() => {
      if (this.open()) this.look();
    });
    const document = inject(DOCUMENT);
    const view = document.defaultView;
    const look = (): void => this.look();
    // Capture: whichever element scrolls.
    document.addEventListener('scroll', look, true);
    view?.addEventListener('resize', look);
    this.destroyRef.onDestroy(() => {
      document.removeEventListener('scroll', look, true);
      view?.removeEventListener('resize', look);
    });
  }

  /** An entry is in sight when its end is between the top of the window and the row of the button, which stays over the list. */
  private look(): void {
    if (!this.inWindow() || this.allSeen()) return;
    const foot = this.host.querySelector('.foot');
    const entries = [...this.host.querySelectorAll('li.notice')];
    if (foot === null || entries.length === 0) return;
    const limit = Math.min(foot.getBoundingClientRect().top, this.host.ownerDocument.defaultView!.innerHeight);
    for (const entry of entries) {
      const end = entry.getBoundingClientRect().bottom;
      if (end >= 0 && end <= limit + 1) this.sighted.add(entry);
    }
    if (entries.every((entry) => this.sighted.has(entry))) this.allSeen.set(true);
  }

  protected readInWindow(at: string): void {
    void this.outside?.confirm({ at, kind: KC_NOTICES_WINDOW_STEP, ref: 'new' }).then(() => this.resource.refresh());
  }

  ngOnInit(): void {
    this.resource.load();
    this.elsewhere.looks.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(() => {
      if (!this.inWindow() && (this.open()?.notices.length ?? 0) > 0) this.resource.refresh();
    });
  }

  protected keys(kind: string): OwnerNoticeKeys {
    return Object.hasOwn(OWNER_NOTICE_KEYS, kind) ? OWNER_NOTICE_KEYS[kind] : OWNER_NOTICE_OTHER_KEYS;
  }

  protected placeOf(kind: string): KcOwnerNoticePlace | null {
    const place = this.keys(kind).place;
    return place === undefined ? null : (this.places?.[place] ?? null);
  }

  protected isToday(utc: string): boolean {
    return new Date(utc).toDateString() === new Date().toDateString();
  }

  protected clock(utc: string): string {
    return new Intl.DateTimeFormat(this.language(), { timeStyle: 'short' }).format(new Date(utc));
  }

  protected seen(shown: OwnerNotices): void {
    if (this.busy()) return;
    this.busy.set(true);
    toLoadAnswer(this.api.noticesSeen(shown.notices.map((notice) => notice.id)), this.handledByApp)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe((answer) => {
        this.busy.set(false);
        const failure = errorKeyOfLoad(answer);
        if (failure !== null) this.notifier.error(failure);
        if (answer.ok) {
          this.marked.emit();
          this.resource.load();
        }
      });
  }
}
