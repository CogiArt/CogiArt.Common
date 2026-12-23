// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Mirrors the rules of the API for a provider address. endpointChanged: a changed scheme, host or port (the path and the case
 * of the host do not count) makes the server drop the stored key; the page shows its warning from this answer before anything
 * is saved. isAllowedProviderAddress: the one endpoint rule of the API for adding and changing a provider: https; http to the
 * computer running the app (the server in server mode, never the browser's computer) also with a key; http to another computer only while the provider needs no key (the server deletes a stored key
 * when the box is off, so it then holds none), or also with a key when the app allows it (allowKeyOverPlainHttp, from
 * GET api/llm/administration); never a user name or password, a query or a fragment. isLocalNetworkAddress: the address
 * stays on this computer or in a private network (10/8, 172.16/12, 192.168/16, fc00::/7); such a provider is taken to need no
 * key when it is added, which changes nothing about what is allowed. isThisComputer: localhost,
 * 127.x.x.x or [::1], i.e. the computer running the app (the texts say so; the name stays for the callers).
 * unencryptedHintKey: the sentence for plain http to any other computer (the forms say that the text can be read on the way; it
 * changes nothing about what is allowed): one for an address of a private network, one for every other host; else null. storedAddressLength: the length the server counts, because it appends a trailing slash.
 * @param storedBaseUrl - The address stored today; null when there is none
 * @param typedBaseUrl - What the owner typed (blank = keep the stored address)
 * @param value - The address of a provider as typed
 * @param requiresApiKey - The provider needs a key (after the save)
 * @param allowKeyOverPlainHttp - The app lets a key go over plain http to another computer (default false: the API's default)
 * @param hostname - The host name of an address
 */
export const HTTP = 'http:';
export const HTTPS = 'https:';
const HTTP_PROTOCOLS: readonly string[] = [HTTP, HTTPS];
const FRAGMENT_MARK = '#';
const QUERY_MARK = '?';
const AUTHORITY_START = '//';
const PATH_START = '/';
const USER_INFO_MARK = '@';
const TRAILING_SLASH_LENGTH = 1;
const LOCAL_HOST_NAME = 'localhost';
const UNENCRYPTED_NETWORK_KEY = 'ai-settings.provider.address-unencrypted';
const UNENCRYPTED_KEY = 'ai-settings.provider.address-unencrypted-public';
const IPV6_LOOPBACK = '[::1]';
const IPV4_LOOPBACK = /^127(?:\.\d{1,3}){3}$/;
const IPV4_PRIVATE = /^(?:10\.\d{1,3}|192\.168|172\.(?:1[6-9]|2\d|3[01]))(?:\.\d{1,3}){2}$/;
const IPV6_UNIQUE_LOCAL = /^\[f[cd][0-9a-f]{2}:/;

function parse(value: string): URL | null {
  try {
    return new URL(value.trim());
  } catch {
    return null;
  }
}

export function isAbsoluteHttpUrl(value: string): boolean {
  const url = parse(value);
  return url !== null && HTTP_PROTOCOLS.includes(url.protocol);
}

export function isThisComputer(hostname: string): boolean {
  const host = hostname.toLowerCase();
  return host === LOCAL_HOST_NAME || host === IPV6_LOOPBACK || IPV4_LOOPBACK.test(host);
}

export function isLocalNetworkAddress(value: string): boolean {
  const url = parse(value);
  if (url === null || !HTTP_PROTOCOLS.includes(url.protocol)) return false;
  const host = url.hostname.toLowerCase();
  return isThisComputer(host) || IPV4_PRIVATE.test(host) || IPV6_UNIQUE_LOCAL.test(host);
}

function hasUserInfo(text: string, url: URL): boolean {
  if (url.username !== '' || url.password !== '') return true;
  const start = text.indexOf(AUTHORITY_START);
  const authority = start < 0 ? '' : text.slice(start + AUTHORITY_START.length).split(PATH_START)[0];
  return authority.includes(USER_INFO_MARK);
}

export function storedAddressLength(value: string): number {
  const text = value.trim();
  return text.endsWith(PATH_START) ? text.length : text.length + TRAILING_SLASH_LENGTH;
}

export function isAllowedProviderAddress(value: string, requiresApiKey: boolean, allowKeyOverPlainHttp = false): boolean {
  const text = value.trim();
  const url = parse(text);
  if (url === null || text.includes(FRAGMENT_MARK) || text.includes(QUERY_MARK) || hasUserInfo(text, url)) {
    return false;
  }
  return (
    url.protocol === HTTPS ||
    (url.protocol === HTTP && (!requiresApiKey || allowKeyOverPlainHttp || isThisComputer(url.hostname)))
  );
}

export function endpointChanged(storedBaseUrl: string | null, typedBaseUrl: string): boolean {
  if (typedBaseUrl.trim() === '') {
    return false;
  }
  const typed = parse(typedBaseUrl);
  if (typed === null) {
    return false;
  }
  const stored = storedBaseUrl === null ? null : parse(storedBaseUrl);
  if (stored === null) {
    return true;
  }
  return stored.protocol !== typed.protocol || stored.hostname !== typed.hostname || stored.port !== typed.port;
}

export function unencryptedHintKey(value: string): string | null {
  const url = parse(value);
  if (url === null || url.protocol !== HTTP || isThisComputer(url.hostname)) return null;
  return isLocalNetworkAddress(value) ? UNENCRYPTED_NETWORK_KEY : UNENCRYPTED_KEY;
}
