// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * An address as it is shown for a confirmation. One with letters outside ASCII, which can look like others, is shown with its host in the
 * ASCII form; a user name before the host, which can be read as the host, is left out. Any other address stays as it is.
 * @param address - The address as stored; text that is no address stays as it is
 */
export function kcDisplayAddress(address: string): string {
  if (!URL.canParse(address)) return address;
  const url = new URL(address);
  if (PLAIN_ASCII.test(address) && url.username === '' && url.password === '') return address;
  url.username = '';
  url.password = '';
  return url.href;
}

const PLAIN_ASCII = /^[\x20-\x7E]*$/;
