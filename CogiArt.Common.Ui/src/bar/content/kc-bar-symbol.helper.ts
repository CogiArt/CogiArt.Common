// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/** The symbols a button of KcBarContent may name. */
import { IconDefinition } from '@fortawesome/angular-fontawesome';
import { faCheck, faEllipsis, faGear, faPaperclip, faQuoteRight, faFileLines, faRightToBracket, faRotateRight, faVolumeXmark, faXmark } from '@fortawesome/free-solid-svg-icons';

const SYMBOLS: ReadonlyMap<string, IconDefinition> = new Map([
  ['settings', faGear],
  ['silence', faVolumeXmark],
  ['attach', faPaperclip],
  ['verbatim', faQuoteRight],
  ['confirm', faCheck],
  ['format', faFileLines],
  ['sign-in', faRightToBracket],
  ['retry', faRotateRight],
  ['remove', faXmark],
]);

export function kcBarSymbol(name: string): IconDefinition {
  return SYMBOLS.get(name) ?? faEllipsis;
}
