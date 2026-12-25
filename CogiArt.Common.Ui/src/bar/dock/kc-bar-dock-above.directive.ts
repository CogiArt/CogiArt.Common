// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Marks what stands above the bar inside kc-bar-dock: notices and small buttons. A template, so that nothing of it is created where the dock is not shown.
 */
import { Directive, inject, TemplateRef } from '@angular/core';

@Directive({ selector: 'ng-template[kcBarDockAbove]' })
export class KcBarDockAboveDirective {
  readonly template = inject<TemplateRef<unknown>>(TemplateRef);
}
