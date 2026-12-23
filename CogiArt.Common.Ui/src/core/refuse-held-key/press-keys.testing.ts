// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The keyboard as a browser drives a button: Enter activates on keydown, also on each repeat, and Space activates the focused
 * button on release. A prevented event activates nothing.
 */
const send = (target: HTMLElement, type: 'keydown' | 'keyup', key: string, repeat = false): boolean =>
  target.dispatchEvent(new KeyboardEvent(type, { key, repeat, bubbles: true, cancelable: true }));

export function pressEnter(target: HTMLElement, repeat = false): boolean {
  const activated = send(target, 'keydown', 'Enter', repeat);
  if (activated && target.matches('button')) target.click();
  return activated;
}

export function pressSpace(target: HTMLElement, repeat = false): boolean {
  return send(target, 'keydown', ' ', repeat);
}

export function releaseSpace(target: HTMLElement): void {
  if (send(target, 'keyup', ' ') && target.matches('button')) target.click();
}
