// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Draws a QR code in the page, from a text, without any network and without HTML strings: the package uqr (pinned exactly, no
 * dependencies, only in this entry) computes the module matrix with error correction M (raised when the size allows) and a quiet zone of
 * four modules; the component draws one SVG square per dark module through attribute bindings, dark on a light square in every colour
 * theme (tokens qrCodeDark and qrCodeLight). The text is a secret (an otpauth address): it is never logged and never put into an
 * attribute, a title or an address; the accessible name is a fixed i18n text. When the text cannot be encoded, a short notice shows.
 * @param data - The text to encode
 * @param labelKey - i18n key of the accessible name
 */
import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { TranslateModule } from '@ngx-translate/core';
import { encode } from 'uqr';
import { QrMatrix } from './qr-matrix.interface';

const VIEW_BOX_ORIGIN = '0 0';
const QR_BORDER_MODULES = 4;
const QR_ERROR_CORRECTION = 'M';
const DEFAULT_LABEL_KEY = 'auth.totp.qr-label';

@Component({
  selector: 'kc-qr-code',
  imports: [TranslateModule],
  templateUrl: './kc-qr-code.component.html',
  styleUrl: './kc-qr-code.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class KcQrCodeComponent {
  readonly data = input.required<string>();
  readonly labelKey = input<string>(DEFAULT_LABEL_KEY);

  protected readonly matrix = computed<QrMatrix | null>(() => {
    try {
      const qr = encode(this.data(), { ecc: QR_ERROR_CORRECTION, boostEcc: true, border: QR_BORDER_MODULES });
      const dark = qr.data.flatMap((row, y) => row.flatMap((isDark, x) => (isDark ? [{ x, y }] : [])));
      return { size: qr.size, dark };
    } catch {
      return null;
    }
  });

  protected readonly viewBox = computed(() => {
    const size = this.matrix()?.size ?? 0;
    return `${VIEW_BOX_ORIGIN} ${size} ${size}`;
  });
}