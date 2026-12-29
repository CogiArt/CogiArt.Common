// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * How long conversations are kept in all apps, on a settings page of the house. A longer time counts at once; a shorter one asks
 * first, waits a day and can be taken back until then.
 */
import { HttpErrorResponse, HttpStatusCode } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, DestroyRef, ElementRef, inject, Injector, OnInit, signal } from '@angular/core';
import { TranslateModule } from '@ngx-translate/core';
import { finalize, Observable } from 'rxjs';
import { KcTimestampPipe, LoadedResource } from '../../core';
import { KC_CONFIRM_DIALOG_TITLE_ID, KC_DIALOG_OPENER, KcConfirmDialogComponent } from '../../core/dialog';
import { focusCardHeading } from '../../core/focus/kc-focus-card-heading.helper';
import { KcRefuseHeldKeyDirective } from '../../core/refuse-held-key/kc-refuse-held-key.directive';
import { LanguageService } from '../../language';
import { ConversationRetention } from '../shared/conversation-retention.interface';
import { DataConversationRetentionService } from '../shared/data-conversation-retention.service';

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
  private readonly dialogs = inject(KC_DIALOG_OPENER);
  private readonly injector = inject(Injector);
  private readonly destroyRef = inject(DestroyRef);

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
    this.busy.set(true);
    const dialog = this.dialogs.open(KcConfirmDialogComponent, {
      injector: this.injector,
      titleId: KC_CONFIRM_DIALOG_TITLE_ID,
      configure: (confirm) => confirm.configure({ ...SHORTEN_DIALOG, messageParams: {} }),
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
        this.errorKey.set(failure.status === HttpStatusCode.Conflict ? NOTHING_WAITS_KEY : SAVE_FAILED_KEY);
        this.showStored(select);
        this.setting.load();
      },
    });
  }

  private showStored(select: HTMLSelectElement): void {
    select.value = String(this.chosen() ?? '');
  }
}
