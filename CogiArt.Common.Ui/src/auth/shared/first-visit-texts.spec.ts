// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Guard for the texts a new person reads first: every language names what really exists and says what happens next.
 */
import llmDe from '../../llm/i18n/de.json';
import llmEn from '../../llm/i18n/en.json';
import llmFr from '../../llm/i18n/fr.json';
import llmIt from '../../llm/i18n/it.json';
import appLinkDe from '../../app-link/i18n/de.json';
import appLinkEn from '../../app-link/i18n/en.json';
import appLinkFr from '../../app-link/i18n/fr.json';
import appLinkIt from '../../app-link/i18n/it.json';
import { KC_APP_LINK_CODE_HINT_NAMES } from '../../testing/first-visit-texts.testing';
import de from '../i18n/de.json';
import en from '../i18n/en.json';
import fr from '../i18n/fr.json';
import it_ from '../i18n/it.json';

const AUTH: Record<string, Record<string, string>> = { de, en, fr, it: it_ };
const APP_LINK: Record<string, Record<string, string>> = { de: appLinkDe, en: appLinkEn, fr: appLinkFr, it: appLinkIt };
const LLM: Record<string, Record<string, string>> = { de: llmDe, en: llmEn, fr: llmFr, it: llmIt };
const NO_MODEL_KEYS = ['ai-settings.readiness.no-model', 'ai-settings.readiness.no-model-source-card'];
const INSTALLER = /Installationsprogramm|installer|programme d.installation|programma di installazione/i;
const FRESH_MINUTES = '15';

describe('texts of the first visit', () => {
  it('names no installer', () => {
    for (const [language, texts] of Object.entries(AUTH)) {
      expect(Object.keys(texts).filter((key) => INSTALLER.test(texts[key])), language).toEqual([]);
    }
  });

  it('says how long a confirmation at the source lasts', () => {
    for (const [language, texts] of Object.entries(AUTH)) expect(texts['auth.house.proof.text'], language).toContain(FRESH_MINUTES);
  });

  it('says where the code goes with the titles the other app shows', () => {
    for (const [language, texts] of Object.entries(APP_LINK)) {
      const hint = texts['app-link.clients.code-hint'];
      for (const key of KC_APP_LINK_CODE_HINT_NAMES) expect(hint, `${language} ${key}`).toContain(texts[key]);
      expect(hint, `${language}: an app that signs in at the house takes no code`).not.toContain(texts['app-link.source.title-house']);
      expect(hint, language).toContain('{{time}}');
    }
  });

  it('names the button that marks a notice as read in the advice of a new connection', () => {
    for (const [language, texts] of Object.entries(AUTH)) {
      expect(texts['auth.notices.connected-to-house-act'], language).toContain(texts['auth.notices.seen']);
    }
  });

  it('names both buttons in that advice where the bar only leads to the window', () => {
    for (const [language, texts] of Object.entries(AUTH)) {
      const last = texts['auth.notices.connected-to-house-act-view'].split('. ').at(-1);
      expect(last, language).toContain(texts['auth.notices.view']);
      expect(last, language).toContain(texts['auth.notices.seen']);
    }
  });

  it('gives the three steps to a first model a line each', () => {
    for (const [language, texts] of Object.entries(LLM)) {
      for (const key of NO_MODEL_KEYS) {
        const steps = texts[key].split('\n').slice(1);
        expect(steps.map((step) => step.slice(0, 3)), `${language} ${key}`).toEqual(['1. ', '2. ', '3. ']);
      }
    }
  });

  it('warns first in the advice of a new connection and reassures after', () => {
    for (const [language, texts] of Object.entries(AUTH)) {
      const sentences = texts['auth.notices.connected-to-house-act'].split('. ');
      expect(sentences[0], language).not.toContain(texts['auth.notices.seen']);
      expect(sentences.at(-1), language).toContain(texts['auth.notices.seen']);
    }
  });

  it('writes German without the sharp s', () => {
    expect([...Object.values(de), ...Object.values(appLinkDe)].filter((text) => text.includes('ß'))).toEqual([]);
  });
});
