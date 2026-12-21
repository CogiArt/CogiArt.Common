// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { missingAppKeys } from '@cogiart/common/appearance';
import { missingRequiredAppKeys, TranslationCatalogue } from '@cogiart/common/core';
import { DEVICES_REQUIRED_APP_KEYS } from '@cogiart/common/devices';
import { LLM_REQUIRED_APP_KEYS } from '@cogiart/common/llm';
import { MCP_REQUIRED_APP_KEYS } from '@cogiart/common/mcp';
import { MCP_CLIENT_REQUIRED_APP_KEYS } from '@cogiart/common/mcp-client';
import { SPEECH_REQUIRED_APP_KEYS } from '@cogiart/common/speech';
import deTexts from './de.json';
import enTexts from './en.json';
import frTexts from './fr.json';
import itTexts from './it.json';

const CATALOGUES: Readonly<Record<string, TranslationCatalogue>> = { de: deTexts, en: enTexts, fr: frTexts, it: itTexts };

describe('demo language files', () => {
  it.each(Object.keys(CATALOGUES).map((language) => [language]))('%s brings every text the appearance card needs from the app', (language) => {
    expect(missingAppKeys(CATALOGUES[language])).toEqual([]);
  });

  it.each(Object.keys(CATALOGUES).map((language) => [language]))('%s brings every text the speech cards need from the app', (language) => {
    expect(missingRequiredAppKeys(CATALOGUES[language], SPEECH_REQUIRED_APP_KEYS)).toEqual([]);
  });

  it.each(Object.keys(CATALOGUES).map((language) => [language]))('%s brings every text the LLM section needs from the app and the label of its task', (language) => {
    expect(missingRequiredAppKeys(CATALOGUES[language], [...LLM_REQUIRED_APP_KEYS, 'demo.task.writing'])).toEqual([]);
  });

  it.each(Object.keys(CATALOGUES).map((language) => [language]))('%s brings every text the MCP token card needs from the app', (language) => {
    expect(missingRequiredAppKeys(CATALOGUES[language], MCP_REQUIRED_APP_KEYS)).toEqual([]);
  });

  it.each(Object.keys(CATALOGUES).map((language) => [language]))('%s brings every text the device card needs from the app', (language) => {
    expect(missingRequiredAppKeys(CATALOGUES[language], DEVICES_REQUIRED_APP_KEYS)).toEqual([]);
  });

  it.each(Object.keys(CATALOGUES).map((language) => [language]))('%s brings every text the McpClient cards need from the app', (language) => {
    expect(missingRequiredAppKeys(CATALOGUES[language], MCP_CLIENT_REQUIRED_APP_KEYS)).toEqual([]);
  });

  it('have the same sorted keys in every language and no empty text', () => {
    const germanKeys = Object.keys(deTexts);
    expect(germanKeys).toEqual([...germanKeys].sort());
    for (const [language, catalogue] of Object.entries(CATALOGUES)) {
      expect(Object.keys(catalogue), language).toEqual(germanKeys);
      expect(Object.values(catalogue).filter((value) => !value.trim()), language).toEqual([]);
    }
  });
});