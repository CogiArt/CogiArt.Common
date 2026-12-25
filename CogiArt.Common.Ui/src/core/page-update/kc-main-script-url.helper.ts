// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The address of the main script a document loads, or null when it names none.
 * @param source - The document to read
 * @param base - What a relative script address is relative to
 */
import { KC_MAIN_SCRIPT_PATTERN, KC_SCRIPT_SELECTOR } from './kc-page-update.constants';

export function kcMainScriptUrl(source: Document, base: string): URL | null {
  const addresses = Array.from(source.querySelectorAll?.(KC_SCRIPT_SELECTOR) ?? []).flatMap((script) => {
    const address = script.getAttribute('src')!;
    return URL.canParse(address, base) ? [new URL(address, base)] : [];
  });
  return addresses.find((address) => KC_MAIN_SCRIPT_PATTERN.test(address.pathname)) ?? null;
}
