// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Lets a component report unsaved input for as long as it lives; call it in an injection context.
 * @param report - input: true while typed input is not saved; once: true while a value shown only once is on the page
 */
import { DestroyRef, inject, untracked } from '@angular/core';
import { KcUnsavedInputService } from './kc-unsaved-input.service';
import { KcUnsavedReport } from './kc-unsaved-report.interface';

export function kcReportUnsavedInput(report: KcUnsavedReport): void {
  const service = inject(KcUnsavedInputService);
  const forget = untracked(() => service.register(report));
  inject(DestroyRef).onDestroy(() => untracked(forget));
}
