// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The open security notices of the owner, for the top of the page after the sign-in: what happened, the name in quotation marks and as
 * plain text (it comes from outside and is not proven), when, and what to do when it was not the owner. One button marks exactly the
 * notices on screen as seen; older ones follow. A restricted session (recovery code) has no button. Without an open notice nothing
 * is shown.
 */
import { ChangeDetectionStrategy, Component, DestroyRef, inject, OnInit, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { TranslateModule } from '@ngx-translate/core';
import { errorKeyOfLoad, injectErrorHandledByApp, KC_NOTIFIER, KcSessionRestrictionService, KcTimestampPipe, LoadedResource, toLoadAnswer } from '../../core';
import { LanguageService } from '../../language';
import { DataAuthService } from '../shared/data-auth.service';
import { OWNER_NOTICE_KEYS, OWNER_NOTICE_OTHER_KEYS } from '../shared/owner-notice-keys.constants';
import { OwnerNotices } from '../shared/owner-notices.interface';

@Component({
  selector: 'kc-owner-notices',
  imports: [TranslateModule, KcTimestampPipe],
  templateUrl: './kc-owner-notices.component.html',
  styleUrl: './kc-owner-notices.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class KcOwnerNoticesComponent implements OnInit {
  private readonly api = inject(DataAuthService);
  private readonly notifier = inject(KC_NOTIFIER);
  private readonly handledByApp = injectErrorHandledByApp();
  private readonly destroyRef = inject(DestroyRef);
  private readonly resource = new LoadedResource<OwnerNotices | null>(() => this.api.notices(), null, this.destroyRef);
  protected readonly open = this.resource.value;
  protected readonly errorKey = this.resource.errorKey;
  protected readonly restricted = inject(KcSessionRestrictionService).restricted;
  protected readonly language = inject(LanguageService).language;
  protected readonly busy = signal(false);

  ngOnInit(): void {
    this.resource.load();
  }

  protected keys(kind: string): { readonly what: string; readonly act: string } {
    return Object.hasOwn(OWNER_NOTICE_KEYS, kind) ? OWNER_NOTICE_KEYS[kind] : OWNER_NOTICE_OTHER_KEYS;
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
        if (answer.ok) this.resource.load();
      });
  }
}
