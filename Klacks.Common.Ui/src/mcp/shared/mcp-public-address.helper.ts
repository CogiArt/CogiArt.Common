// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Tells whether the public address of the app would make an external AI tool send its token over plain http to another machine:
 * true for an http address whose host is not this machine (localhost, a name below .localhost, 127.0.0.0/8 or ::1). An https
 * address, a loopback address and an address that cannot be parsed give false (the last one is not judged here).
 * @param baseUrl - The public address of the app (KC_MCP_PUBLIC_BASE_URL)
 */
const LOCALHOST = 'localhost';
const LOCALHOST_SUFFIX = '.localhost';
const IPV6_LOOPBACK = '[::1]';
const IPV4_LOOPBACK_PATTERN = /^127(?:\.\d{1,3}){3}$/;
const PLAIN_HTTP = 'http:';

export function isPlainHttpToAnotherMachine(baseUrl: string): boolean {
  if (!URL.canParse(baseUrl)) return false;
  const url = new URL(baseUrl);
  if (url.protocol !== PLAIN_HTTP) return false;
  const host = url.hostname.toLowerCase();
  const loopback = host === LOCALHOST || host.endsWith(LOCALHOST_SUFFIX) || host === IPV6_LOOPBACK || IPV4_LOOPBACK_PATTERN.test(host);
  return !loopback;
}
