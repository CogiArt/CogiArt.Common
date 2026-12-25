// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The title of the card that takes settings over from another app, for the card itself and for the texts of an app that has it.
 * @param atHouse - True where the app signs in at the house; left out, the kind of the session says it
 */
import { KcSessionKindValue } from '../session/kc-session-kind.constants';
import { kcSessionKind } from '../session/kc-session-kind.state';

export const KC_SOURCE_CARD_TITLE_KEY = 'app-link.source.title';
export const KC_SOURCE_CARD_TITLE_AT_HOUSE_KEY = 'app-link.source.title-house';

export function kcSourceCardTitleKey(atHouse = kcSessionKind() !== KcSessionKindValue.OWN): string {
  return atHouse ? KC_SOURCE_CARD_TITLE_AT_HOUSE_KEY : KC_SOURCE_CARD_TITLE_KEY;
}
