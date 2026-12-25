// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Marks what floats over the bar inside kc-bar-dock (a conversation, a bubble): above it, or below it near the top of the window. A template, so that nothing of it is created where the dock is not shown.
 */
import { Directive, inject, TemplateRef } from '@angular/core';

@Directive({ selector: 'ng-template[kcBarDockOverlay]' })
export class KcBarDockOverlayDirective {
  readonly template = inject<TemplateRef<unknown>>(TemplateRef);
}
