// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Base of the three role icons (pattern of the icon components of the owner's other apps: one standalone component per icon, inline SVG, colour from tokens).
 */
import { Directive } from '@angular/core';
import { KC_ICON_STROKE_WIDTH, KC_ICON_VIEW_BOX } from './kc-icon.constants';

@Directive()
export abstract class KcIconBaseDirective {
  protected readonly viewBox = KC_ICON_VIEW_BOX;
  protected readonly strokeWidth = KC_ICON_STROKE_WIDTH;
}
