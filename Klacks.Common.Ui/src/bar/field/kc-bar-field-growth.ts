// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Lets a projected textarea grow with its content up to a maximum number of rows and then scroll; it only sets the height and the
 * overflow of the element through the CSSOM and never reads or writes its text.
 * @param field - The textarea (or input) to size
 * @param enabled - Whether the field grows at all; a field that does not grow is left untouched
 * @param maxRows - The number of lines at which the growth stops
 */
import { FITTED_OVERFLOW, GROWN_OVERFLOW, NO_RESIZE, NORMAL_LINE_HEIGHT_RATIO, RESIZE_PROPERTY } from './kc-bar-field.constants';

export class KcBarFieldGrowth {
  constructor(
    private readonly field: HTMLInputElement | HTMLTextAreaElement,
    private readonly enabled: () => boolean,
    private readonly maxRows: () => number,
  ) {}

  resize(): void {
    if (!this.enabled()) {
      return;
    }

    const field = this.field;
    field.style.setProperty(RESIZE_PROPERTY, NO_RESIZE);
    field.style.height = '';
    const style = getComputedStyle(field);
    const content = field.scrollHeight;
    if (content === 0) {
      return;
    }

    const border = this.pixels(style.borderTopWidth) + this.pixels(style.borderBottomWidth);
    const padding = this.pixels(style.paddingTop) + this.pixels(style.paddingBottom);
    const wanted = content + border;
    const maximum = this.lineHeight(style) * this.maxRows() + padding + border;
    field.style.height = `${Math.min(wanted, maximum)}px`;
    field.style.overflowY = wanted > maximum ? GROWN_OVERFLOW : FITTED_OVERFLOW;
  }

  private lineHeight(style: CSSStyleDeclaration): number {
    const line = this.pixels(style.lineHeight);
    return line > 0 ? line : this.pixels(style.fontSize) * NORMAL_LINE_HEIGHT_RATIO;
  }

  private pixels(value: string): number {
    const parsed = parseFloat(value);
    return Number.isFinite(parsed) ? parsed : 0;
  }
}
