// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Takes the setup code from a setup link (the fragment "#code=..." of the page address, which a browser never sends to the server) and
 * removes the fragment from the address and the history entry at once, so the code does not stay in the address bar or the history.
 * @param location - The page address (window.location)
 * @param history - The history of the page (window.history)
 */
const CODE_PARAMETER = 'code';
const FRAGMENT_MARK = '#';

export function takeSetupLinkCode(location: Location, history: History): string | null {
  if (!location.hash.startsWith(FRAGMENT_MARK)) return null;
  const code = new URLSearchParams(location.hash.slice(FRAGMENT_MARK.length)).get(CODE_PARAMETER);
  if (code === null) return null;
  history.replaceState(history.state, '', `${location.pathname}${location.search}`);
  return code.trim() === '' ? null : code.trim();
}