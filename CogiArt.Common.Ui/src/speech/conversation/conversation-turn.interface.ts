// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * What the conversation mode hands to the app to be sent.
 * @param text - The recognised words of one turn
 * @param origin - Always Heard: sent by itself, never reviewed by the person
 * @param language - The language that was chosen when the words were recognised
 */
import { KcBarOrigin } from '../../bar/provenance/kc-bar-origin.constants';
import { UiLanguage } from '../../core';

export interface ConversationTurn {
  readonly text: string;
  readonly origin: typeof KcBarOrigin.HEARD;
  readonly language: UiLanguage;
}
