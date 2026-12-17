// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The inputs the library hands to the app's explanation extras (KC_EXPLANATION_EXTRAS), e.g. a speaker that reads the text aloud
 * and an icon that asks the app's assistant about the topic.
 * @param topic - The topic of the explanation (e.g. microphone, speech-models); null where no topic fits
 * @param text - The translated explanation text; null for the inline explain icon of a hint, which has no text to read
 * @param describedBy - The id of the element the extras describe (the explanation text); null when there is none
 */
export interface KcExplanationExtrasInputs {
  readonly topic: string | null;
  readonly text: string | null;
  readonly describedBy: string | null;
}
