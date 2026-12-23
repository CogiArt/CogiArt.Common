// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Whole-word, case-sensitive check of a text for the product names a library catalogue must never carry, and for the retired names listed in rename/rename-stamp.json.
 * @param PRODUCT_NAME_PATTERN - Matches the current product names as whole words
 * @param STAMP_RELATIVE - rename-stamp.json below the repository root, source of the retired names (found by walking up)
 */
import { existsSync, readFileSync } from 'fs';
import { dirname, join } from 'path';
import { fileURLToPath } from 'url';

const PRODUCT_NAME_PATTERN = /\b(Auditus|Dictor|Ratio|Visus|Ianus|Dodi|Klacksy)\b/;
const STAMP_RELATIVE = join('rename', 'rename-stamp.json');

const findStampPath = (): string => {
  for (let directory = dirname(fileURLToPath(import.meta.url)); ; directory = dirname(directory)) {
    if (existsSync(join(directory, STAMP_RELATIVE))) return join(directory, STAMP_RELATIVE);
    if (dirname(directory) === directory) throw new Error('rename/rename-stamp.json not found above ' + dirname(fileURLToPath(import.meta.url)));
  }
};

const retiredNamePattern = (): RegExp => {
  const retired = (JSON.parse(readFileSync(findStampPath(), 'utf8')) as { retired?: string[] }).retired ?? [];
  return new RegExp('\\b(' + retired.join('|') + ')\\b', 'i');
};

export const namesAProduct = (text: string): boolean => PRODUCT_NAME_PATTERN.test(text) || retiredNamePattern().test(text);
