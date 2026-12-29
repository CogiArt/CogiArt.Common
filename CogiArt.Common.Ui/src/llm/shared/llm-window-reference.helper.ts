// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Writes an id as a reference of a window step and reads it back: ids may hold characters an address of the step may not.
 * @param id - The id, or the reference to read
 */
export function kcEncodeWindowReference(id: string): string {
  const bytes = new TextEncoder().encode(id);
  return btoa(Array.from(bytes, (byte) => String.fromCharCode(byte)).join('')).replaceAll('+', '-').replaceAll('/', '_').replaceAll('=', '');
}

export function kcDecodeWindowReference(reference: string): string {
  try {
    const bytes = Uint8Array.from(atob(reference.replaceAll('-', '+').replaceAll('_', '/')), (char) => char.charCodeAt(0));
    return new TextDecoder().decode(bytes);
  } catch {
    return '';
  }
}
