// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Guard for the language files of the library areas (src/<area>/i18n): per area one file per language and no other, the keys of
 * German in every file, sorted keys, no empty text, the placeholders of English in every language, German without "ß" and without
 * the formal address, French without the familiar address, no key defined by two areas, and every key written in the library code
 * exists in a library file or is a text the app must bring. Keys are always written out in full in code, so this scan sees them.
 */
import { existsSync, readdirSync, readFileSync } from 'fs';
import { dirname, join, relative, resolve } from 'path';
import { fileURLToPath } from 'url';
import { APPEARANCE_REQUIRED_APP_KEYS } from '../appearance/required-app-keys.constants';
import { UI_LANGUAGES } from '../core';
import { LLM_REQUIRED_APP_KEYS } from '../llm/required-app-keys.constants';
import { DEVICES_REQUIRED_APP_KEYS } from '../devices/required-app-keys.constants';
import { MCP_REQUIRED_APP_KEYS } from '../mcp/required-app-keys.constants';
import { MCP_CLIENT_OPTIONAL_APP_KEYS, MCP_CLIENT_REQUIRED_APP_KEYS } from '../mcp-client/required-app-keys.constants';
import { SPEECH_OPTIONAL_APP_KEYS, SPEECH_REQUIRED_APP_KEYS } from '../speech/required-app-keys.constants';
import { BUILD_OUTPUT_FOLDERS, collectFiles } from '../testing/source-files.testing';

const UI_ROOT = resolve(dirname(fileURLToPath(import.meta.url)), '..', '..');
const SRC = join(UI_ROOT, 'src');
const I18N = 'i18n';
const JSON_EXTENSION = '.json';
const KEY_PREFIXES: readonly string[] = ['theme', 'profile', 'settings', 'speech', 'common', 'errors', 'assistant', 'ai-settings', 'mcp-settings', 'auth', 'devices', 'mcp-client', 'bar', 'frame', 'app-link', 'reload', 'confirm'];
const REQUIRED_APP_KEYS: readonly string[] = [...APPEARANCE_REQUIRED_APP_KEYS, ...SPEECH_REQUIRED_APP_KEYS, ...LLM_REQUIRED_APP_KEYS, ...MCP_REQUIRED_APP_KEYS, ...DEVICES_REQUIRED_APP_KEYS, ...MCP_CLIENT_REQUIRED_APP_KEYS];
const OPTIONAL_APP_KEYS: readonly string[] = [...MCP_CLIENT_OPTIONAL_APP_KEYS, ...SPEECH_OPTIONAL_APP_KEYS];
const NOT_LIBRARY_CODE: readonly string[] = [...BUILD_OUTPUT_FOLDERS, 'testing', 'guards', 'test-host'];
const PLACEHOLDER = /\{\{\s*([A-Za-z0-9_]+)\s*\}\}/g;
const QUOTED = /(['"`])([a-z][a-z0-9-]*(?:\.[a-z0-9-]+)+)\1/g;
const FAMILIAR_FRENCH_PRONOUN = /(?:^|[^\p{L}])(?:tu|toi|ton|ta|tes|te|t['’])(?![\p{L}])|-(?:toi|tu)(?![\p{L}])/iu;
const FORMAL_ADDRESS = /\b(?:Sie|Ihnen|Ihr|Ihre|Ihren|Ihrem|Ihrer|Ihres)\b/;
const LANGUAGES: string[] = [...UI_LANGUAGES];
const INTERNAL_NAME = /Klacks/;
const THEME_NAME_KEY = 'theme.klacks';
const THIS_COMPUTER: Readonly<Record<string, RegExp>> = {
  de: /\b(?:diese[mnrs]?)\s+(?:Computer|Rechner|Maschine)\b/iu,
  en: /\bthis\s+(?:computer|machine)\b/iu,
  fr: /\b(?:cet\s+ordinateur|cette\s+machine)\b/iu,
  it: /\b(?:questo\s+(?:computer|pc)|questa\s+macchina)\b/iu,
};

type Catalogue = Record<string, unknown>;

const toPosix = (value: string): string => value.split('\\').join('/');
const areas = readdirSync(SRC, { withFileTypes: true })
  .filter((entry) => entry.isDirectory() && existsSync(join(SRC, entry.name, I18N)))
  .map((entry) => entry.name)
  .sort();
const load = (area: string, language: string): Catalogue =>
  JSON.parse(readFileSync(join(SRC, area, I18N, `${language}${JSON_EXTENSION}`), 'utf8')) as Catalogue;
const placeholders = (text: string): string[] => [...text.matchAll(PLACEHOLDER)].map((match) => match[1]).sort();

export function keysInSource(source: string): string[] {
  return [...source.matchAll(QUOTED)].map((match) => match[2]).filter((key) => KEY_PREFIXES.includes(key.split('.')[0]));
}

describe('i18n catalogue of the library', () => {
  it('finds the areas with language files', () => {
    expect(areas).toEqual(['app-link', 'appearance', 'auth', 'bar', 'confirm', 'core', 'devices', 'frame', 'llm', 'mcp', 'mcp-client', 'reload', 'speech', 'theme']);
  });

  describe.each(areas)('area %s', (area) => {
    const catalogue = (language: string): Catalogue => load(area, language);

    it('has one file per language and no other file', () => {
      expect(readdirSync(join(SRC, area, I18N)).sort()).toEqual(LANGUAGES.map((language) => `${language}${JSON_EXTENSION}`).sort());
    });

    it.each(LANGUAGES)('has the keys of German, sorted, in %s', (language) => {
      const keys = Object.keys(catalogue(language));
      expect([...keys].sort()).toEqual(Object.keys(catalogue('de')).sort());
      expect(keys).toEqual([...keys].sort());
    });

    it.each(LANGUAGES)('has a non-empty text for every key in %s and the placeholders of English', (language) => {
      const english = catalogue('en');
      const texts = catalogue(language);
      const problems = Object.keys(english).flatMap((key) => {
        const source = english[key];
        const text = texts[key];
        if (typeof source !== 'string' || typeof text !== 'string' || source.trim() === '' || text.trim() === '') {
          return [`${key}: empty or not a text`];
        }
        return placeholders(source).join() === placeholders(text).join() ? [] : [`${key}: placeholders differ`];
      });
      expect(problems).toEqual([]);
    });

    it.each(LANGUAGES)('never says "this computer" in %s, because the app may run on a server (it names the computer running the app)', (language) => {
      const offenders = Object.entries(catalogue(language))
        .filter(([, text]) => typeof text === 'string' && THIS_COMPUTER[language].test(text))
        .map(([key]) => key);
      expect(offenders).toEqual([]);
    });

    it.each(LANGUAGES)('names no speech product in %s, only the theme that carries the name', (language) => {
      const offenders = Object.entries(catalogue(language))
        .filter(([key, text]) => key !== THEME_NAME_KEY && typeof text === 'string' && INTERNAL_NAME.test(text))
        .map(([key]) => key);
      expect(offenders).toEqual([]);
    });

    it('writes German in Swiss spelling and with du, French with vous', () => {
      const german = Object.entries(catalogue('de')).filter(([, text]) => typeof text === 'string' && (text.includes('ß') || FORMAL_ADDRESS.test(text)));
      const french = Object.entries(catalogue('fr')).filter(([, text]) => typeof text === 'string' && FAMILIAR_FRENCH_PRONOUN.test(text));
      expect([...german, ...french].map(([key]) => key)).toEqual([]);
    });
  });

  it('defines no key in two areas and leaves the texts the app must bring to the app', () => {
    const owners = new Map<string, string[]>();
    for (const area of areas) for (const key of Object.keys(load(area, 'en'))) owners.set(key, [...(owners.get(key) ?? []), area]);

    expect([...owners].filter(([, owning]) => owning.length > 1)).toEqual([]);
    expect([...REQUIRED_APP_KEYS, ...OPTIONAL_APP_KEYS].filter((key) => owners.has(key))).toEqual([]);
  });

  it('knows every key the library code uses', () => {
    const known = new Set([...areas.flatMap((area) => Object.keys(load(area, 'en'))), ...REQUIRED_APP_KEYS, ...OPTIONAL_APP_KEYS]);
    const files = collectFiles(
      SRC,
      (path) => (path.endsWith('.ts') || path.endsWith('.html')) && !path.endsWith('.spec.ts'),
      NOT_LIBRARY_CODE,
    );
    const used = files.flatMap((file) => keysInSource(readFileSync(file, 'utf8')).map((key) => ({ file, key })));

    expect(used.map((entry) => entry.key)).toContain('profile.settings.language-hint');
    expect(used.map((entry) => entry.key)).toContain('settings.speech.privacy');
    expect(used.filter((entry) => !known.has(entry.key)).map((entry) => `${toPosix(relative(UI_ROOT, entry.file))}: ${entry.key}`)).toEqual([]);
  });
});
