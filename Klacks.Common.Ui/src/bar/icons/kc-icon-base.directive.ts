// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Base of the three role icons (pattern of the icon components of the owner's other apps: one standalone component per icon, inline SVG, colour from tokens).
 * @param selected - Draws the icon in the selection colour instead of the standard colour
 */
import { Directive, input } from '@angular/core';
import { KC_ICON_STROKE_WIDTH, KC_ICON_VIEW_BOX } from './kc-icon.constants';

@Directive({
  host: { '[class.kc-icon-selected]': 'selected()' },
})
export abstract class KcIconBaseDirective {
  readonly selected = input(false);
  protected readonly viewBox = KC_ICON_VIEW_BOX;
  protected readonly strokeWidth = KC_ICON_STROKE_WIDTH;
}
