// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The texts an app puts into KcBarContent: a function that translates a key, as a signal that changes with the language and with
 * the loaded translations, so a computed content is built anew then. Call it where a component or service is created.
 */
import { inject, Signal, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { TranslateService } from '@ngx-translate/core';
import { merge } from 'rxjs';

export type KcBarTranslate = (key: string, params?: Record<string, unknown>) => string;

export function kcBarTexts(): Signal<KcBarTranslate> {
  const service = inject(TranslateService);
  const read = (): KcBarTranslate => (key, params) => String(service.instant(key, params));
  const texts = signal(read());
  merge(service.onLangChange, service.onTranslationChange, service.onDefaultLangChange)
    .pipe(takeUntilDestroyed())
    .subscribe(() => texts.set(read()));
  return texts.asReadonly();
}
