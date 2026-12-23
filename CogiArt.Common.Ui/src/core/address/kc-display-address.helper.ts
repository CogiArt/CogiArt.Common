// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * An address as it is shown for a confirmation: where its host holds letters that look like others, in its ASCII form.
 * @param address - The address as stored; text that is no address stays as it is
 */
export function kcDisplayAddress(address: string): string {
  if (!URL.canParse(address)) return address;
  const url = new URL(address);
  return address.toLowerCase().includes(url.host) ? address : url.href;
}
