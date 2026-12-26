// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Writes the field hints of KcBarContent onto the app's field. It only takes back what it has written itself, so a field whose
 * app sets these attributes itself keeps them.
 */
import { KcBarFieldHints } from './kc-bar-content.interface';

export class KcBarFieldHintWriter {
  private readonly written = new Set<string>();

  apply(field: Element | null, hints: KcBarFieldHints | undefined): void {
    if (field === null) return;
    this.write(field, 'aria-label', hints?.label);
    this.write(field, 'placeholder', hints?.placeholder);
    this.write(field, 'maxlength', hints?.maxLength);
  }

  private write(field: Element, name: string, value: string | number | null | undefined): void {
    if (value === null || value === undefined) {
      if (this.written.delete(name)) field.removeAttribute(name);
      return;
    }
    this.written.add(name);
    if (field.getAttribute(name) !== String(value)) field.setAttribute(name, String(value));
  }
}
