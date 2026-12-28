// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/** The symbols a button of KcBarContent or an action of a chat panel's head may name. */
import { IconDefinition } from '@fortawesome/angular-fontawesome';
import { faArrowLeft, faBan, faCheck, faEllipsis, faGear, faPaperclip, faQuoteRight, faFileLines, faRightToBracket, faRotateRight, faUpRightFromSquare, faVolumeXmark, faXmark } from '@fortawesome/free-solid-svg-icons';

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
  ['cancel', faBan],
  ['open', faUpRightFromSquare],
  ['back', faArrowLeft],
]);

export function kcBarSymbol(name: string): IconDefinition {
  return SYMBOLS.get(name) ?? faEllipsis;
}
