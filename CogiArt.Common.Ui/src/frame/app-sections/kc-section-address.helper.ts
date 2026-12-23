// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The one way to address a section of the outline: its element id, the same word as the fragment of its page address.
 * @param key - "all" for the section of all apps, else the role of an app
 * @param path - Route of the settings or profile page
 * @param fragment - Fragment of the current address; any other fragment belongs to the app and gives null
 */
import { KC_SECTION_ALL_APPS, KC_SECTION_ID_PREFIX, KC_SECTION_ROLE_ORDER } from './kc-sections.constants';
import { KcSectionKey } from './kc-section-key.type';

const KEYS: readonly KcSectionKey[] = [KC_SECTION_ALL_APPS, ...KC_SECTION_ROLE_ORDER];

export const kcSectionId = (key: KcSectionKey): string => `${KC_SECTION_ID_PREFIX}${key}`;
export const kcSectionPath = (path: string, key: KcSectionKey): string => `${path}#${kcSectionId(key)}`;
export const kcSectionKeyOf = (fragment: string | null): KcSectionKey | null => KEYS.find((key) => kcSectionId(key) === fragment) ?? null;
