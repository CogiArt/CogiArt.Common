// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The library's notifier on the shared toasts: an error is an alarm, a success a message. An app takes it as its KC_NOTIFIER;
 * inside a frame the frame sets it, so the library's words show in the frame's toasts.
 */
import { inject, Injectable } from '@angular/core';
import { TranslateService } from '@ngx-translate/core';
import { take } from 'rxjs';
import { KcNotifier } from '../../core/kc-notifier.interface';
import { KcToastKind } from './kc-toast-kind.type';
import { KcToastService } from './kc-toast.service';

@Injectable({ providedIn: 'root' })
export class KcToastNotifier implements KcNotifier {
  private readonly toasts = inject(KcToastService);
  private readonly translate = inject(TranslateService);

  error(textKey: string): void {
    this.alarm(textKey);
  }

  success(textKey: string): void {
    this.message(textKey);
  }

  message(textKey: string): void {
    this.show('message', textKey);
  }

  hint(textKey: string): void {
    this.show('hint', textKey);
  }

  alarm(textKey: string): void {
    this.show('alarm', textKey);
  }

  private show(kind: KcToastKind, textKey: string): void {
    this.translate
      .get(textKey)
      .pipe(take(1))
      .subscribe((text: string) => this.toasts.show(kind, text));
  }
}
