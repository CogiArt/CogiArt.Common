// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Marks the content of kc-bar-dock (a kc-bar, or a composer of the app that holds one): `<app-composer *kcBarDockContent />`. A template, so that nothing of it is created where the dock is not shown.
 */
import { Directive, inject, TemplateRef } from '@angular/core';

@Directive({ selector: 'ng-template[kcBarDockContent]' })
export class KcBarDockContentDirective {
  readonly template = inject<TemplateRef<unknown>>(TemplateRef);
}
