// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * How long conversations are kept in all apps, on a settings page of the house. A longer time counts at once; a shorter one waits
 * a day and can be taken back until then. Where a change takes password and code, they are asked for in the one window that says
 * what gets deleted; elsewhere the card asks first in a dialog of its own.
 * @param windowAt - The server whose small window asks for them inside a frame
 */
import { HttpErrorResponse, HttpStatusCode } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, DestroyRef, ElementRef, inject, Injector, input, OnInit, signal } from '@angular/core';
import { TranslateModule } from '@ngx-translate/core';
import { finalize, Observable } from 'rxjs';
import { ownProofContext } from '../../auth/own-proof/kc-own-proof-context.helper';
import { AuthErrorKeys } from '../../auth/shared/auth-error-keys.constants';
import { KcTimestampPipe, LoadedResource } from '../../core';
import { KC_CONFIRM_DIALOG_TITLE_ID, KC_DIALOG_OPENER, KcConfirmDialogComponent } from '../../core/dialog';
import { focusCardHeading } from '../../core/focus/kc-focus-card-heading.helper';
import { KcRefuseHeldKeyDirective } from '../../core/refuse-held-key/kc-refuse-held-key.directive';
import { KC_FRAME_OUTSIDE } from '../../frame/outside/kc-frame-outside.token';
import { LanguageService } from '../../language';
import { ConversationRetention } from '../shared/conversation-retention.interface';
import { appLinkErrorKey } from '../shared/app-link-error-key.helper';
import { DataConversationRetentionService } from '../shared/data-conversation-retention.service';
import { KC_RETENTION_SHORTEN_ACTION, KC_RETENTION_WINDOW_STEP } from '../shared/retention-window-step.constants';

const SAVE_FAILED_KEY = 'app-link.retention.save-failed';
const NOTHING_WAITS_KEY = 'app-link.retention.nothing-waits';
const SHORTEN_DIALOG = {
  titleKey: 'app-link.retention.shorten-title',
  messageKey: 'app-link.retention.shorten-message',
  confirmKey: 'app-link.retention.shorten-confirm',
};

@Component({
  selector: 'kc-conversation-retention-card',
  hostDirectives: [KcRefuseHeldKeyDirective],
  imports: [TranslateModule, KcTimestampPipe],
  templateUrl: './kc-conversation-retention-card.component.html',
  styleUrl: './kc-conversation-retention-card.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class KcConversationRetentionCardComponent implements OnInit {
  private readonly focusRoot = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;
  private readonly api = inject(DataConversationRetentionService);
  private readonly outside = inject(KC_FRAME_OUTSIDE, { optional: true });
  private readonly destroyRef = inject(DestroyRef);
  private readonly dialogs = inject(KC_DIALOG_OPENER);
  private readonly injector = inject(Injector);

  readonly windowAt = input<string | null>(null);

  private readonly setting = new LoadedResource<ConversationRetention | null>(() => this.api.read(), null, this.destroyRef);
  protected readonly loaded = this.setting.value;
  protected readonly loading = this.setting.loading;
  protected readonly loadErrorKey = this.setting.errorKey;
  protected readonly busy = signal(false);
  protected readonly errorKey = signal<string | null>(null);
  protected readonly language = inject(LanguageService).language;
  /** The owner's last choice: a waiting value where there is one. */
  protected readonly chosen = computed(() => this.loaded()?.pendingDays ?? this.loaded()?.days ?? null);

  ngOnInit(): void {
    this.setting.load();
  }

  protected reload(): void {
    this.setting.load();
  }

  protected choose(select: HTMLSelectElement): void {
    const days = Number(select.value);
    const inForce = this.loaded()?.days ?? null;
    if (this.busy()) return;
    this.errorKey.set(null);
    if (inForce !== null && days >= inForce) {
      this.store(this.api.set(days), select);
      return;
    }
    if (!this.loaded()?.proofPerChange) {
      this.askFirst(days, select);
      return;
    }
    const at = this.windowAt();
    if (this.outside && at !== null) {
      this.busy.set(true);
      void this.outside.confirm({ at, kind: KC_RETENTION_WINDOW_STEP, ref: String(days) }).finally(() => {
        this.showStored(select);
        this.busy.set(false);
        this.setting.load();
      });
      return;
    }
    this.store(this.api.set(days, ownProofContext(KC_RETENTION_SHORTEN_ACTION, String(days))), select);
  }

  private askFirst(days: number, select: HTMLSelectElement): void {
    this.busy.set(true);
    const dialog = this.dialogs.open(KcConfirmDialogComponent, {
      injector: this.injector,
      titleId: KC_CONFIRM_DIALOG_TITLE_ID,
      configure: (confirm) => confirm.configure({ ...SHORTEN_DIALOG, messageParams: { target: String(days) } }),
    });
    dialog.result.then(
      () => this.store(this.api.set(days), select),
      () => {
        this.showStored(select);
        this.busy.set(false);
      },
    );
  }

  protected takeBack(select: HTMLSelectElement): void {
    if (this.busy()) return;
    this.errorKey.set(null);
    focusCardHeading(this.focusRoot);
    this.store(this.api.takeBack(), select);
  }

  private store(request: Observable<void>, select: HTMLSelectElement): void {
    this.busy.set(true);
    request.pipe(finalize(() => this.busy.set(false))).subscribe({
      next: () => this.setting.load(),
      error: (failure: HttpErrorResponse) => {
        // A given-up proof is a cancel, not an error to read.
        const given = appLinkErrorKey(failure) === AuthErrorKeys.PROOF_NEEDED;
        this.errorKey.set(given ? null : failure.status === HttpStatusCode.Conflict ? NOTHING_WAITS_KEY : SAVE_FAILED_KEY);
        this.showStored(select);
        this.setting.load();
      },
    });
  }

  private showStored(select: HTMLSelectElement): void {
    select.value = String(this.chosen() ?? '');
  }
}
