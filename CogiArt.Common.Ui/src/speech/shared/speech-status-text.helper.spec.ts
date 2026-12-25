// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import appLinkDe from '../../app-link/i18n/de.json';
import appLinkEn from '../../app-link/i18n/en.json';
import appLinkFr from '../../app-link/i18n/fr.json';
import appLinkIt from '../../app-link/i18n/it.json';
import speechDe from '../../speech/i18n/de.json';
import speechEn from '../../speech/i18n/en.json';
import speechFr from '../../speech/i18n/fr.json';
import speechIt from '../../speech/i18n/it.json';
import { setKcShownSourceCardTitleKey } from '../../core/linked/kc-source-card.state';
import { SpeechStatusKeys } from './speech-error-keys.constants';
import { SpeechStatus } from './speech-status.interface';
import { speechStatusTextKey } from './speech-status-text.helper';

const status = (overrides: Partial<SpeechStatus>): SpeechStatus => ({
  engine: 'LocalStt',
  ready: false,
  reason: null,
  chosenModel: 'Ready',
  ...overrides,
});

const TEXTS: readonly [string, Record<string, string>, Record<string, string>][] = [
  ['de', appLinkDe, speechDe],
  ['en', appLinkEn, speechEn],
  ['fr', appLinkFr, speechFr],
  ['it', appLinkIt, speechIt],
];
const plainQuotes = (text: string): string => text.replaceAll('’', "'");

describe('speechStatusTextKey', () => {
  it.each(TEXTS)('names in %s the title the card shows, and no card without one', (_language, card, speech) => {
    const title = plainQuotes(card['app-link.source.title']);
    const atHouse = plainQuotes(card['app-link.source.title-house']);

    expect(plainQuotes(speech[SpeechStatusKeys.PROVIDER_RESTING_CARD])).toContain(title);
    expect(plainQuotes(speech[SpeechStatusKeys.PROVIDER_RESTING_CARD_HOUSE])).toContain(atHouse);
    expect(plainQuotes(speech[SpeechStatusKeys.PROVIDER_RESTING])).not.toContain(title);
    expect(plainQuotes(speech[SpeechStatusKeys.PROVIDER_RESTING])).not.toContain(atHouse);
  });

  it('is null while the state is not known', () => {
    expect(speechStatusTextKey(null)).toBeNull();
  });

  it('names ready, and the text of each reason', () => {
    expect(speechStatusTextKey(status({ ready: true }))).toBe(SpeechStatusKeys.READY);
    expect(speechStatusTextKey(status({ reason: 'NotConfigured' }))).toBe(SpeechStatusKeys.NOT_CONFIGURED);
    expect(speechStatusTextKey(status({ reason: 'Unreachable' }))).toBe(SpeechStatusKeys.UNREACHABLE);
    expect(speechStatusTextKey(status({ reason: 'Refused' }))).toBe(SpeechStatusKeys.REFUSED);
  });

  it.each([
    [null, SpeechStatusKeys.PROVIDER_RESTING],
    ['app-link.source.title', SpeechStatusKeys.PROVIDER_RESTING_CARD],
    ['app-link.source.title-house', SpeechStatusKeys.PROVIDER_RESTING_CARD_HOUSE],
  ])('names the card that confirms a resting provider only while it is shown: %s', (card, key) => {
    setKcShownSourceCardTitleKey(card);

    expect(speechStatusTextKey(status({ reason: 'ProviderResting' }))).toBe(key);
    setKcShownSourceCardTitleKey(null);
  });

  it('has texts of its own for a cloud model', () => {
    expect(speechStatusTextKey(status({ ready: true, chosenModel: 'NotNeeded' }))).toBe(SpeechStatusKeys.CLOUD_READY);
    expect(speechStatusTextKey(status({ reason: 'CloudKeyMissing', chosenModel: 'NotNeeded' }))).toBe(SpeechStatusKeys.CLOUD_KEY_MISSING);
  });

  it('says "not set up" for a state that is neither ready nor has a reason', () => {
    expect(speechStatusTextKey(status({ engine: 'None' }))).toBe(SpeechStatusKeys.NOT_CONFIGURED);
  });
});
