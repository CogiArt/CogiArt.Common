// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { IconDefinition } from '@fortawesome/fontawesome-svg-core';
import { KC_BRAIN_ICON } from './kc-brain.icon';
import { KC_EAR_ICON } from './kc-ear.icon';
import { KC_MOUTH_ICON } from './kc-mouth.icon';
import { OWN_ICON_PREFIX, OWN_ICON_SIZE } from './own-icon.constants';

const OWN_ICONS: readonly IconDefinition[] = [KC_EAR_ICON, KC_BRAIN_ICON, KC_MOUTH_ICON];
const PATH_DATA = /^(?:[MmLlHhVvCcSsQqTtAaZz]|-?\d+(?:\.\d+)?|[\s,])+$/;
const PATH_DATA_INDEX = 4;

describe('the own icons of the library', () => {
  it('are Font Awesome icon definitions of the own prefix in a square box', () => {
    for (const definition of OWN_ICONS) {
      expect(definition.prefix as string).toBe(OWN_ICON_PREFIX);
      expect(definition.iconName as string).toMatch(/^kc-/);
      expect(definition.icon[0]).toBe(OWN_ICON_SIZE);
      expect(definition.icon[1]).toBe(OWN_ICON_SIZE);
    }
  });

  it('carry one non-empty path string made of path commands', () => {
    for (const definition of OWN_ICONS) {
      const path = definition.icon[PATH_DATA_INDEX];
      expect(typeof path).toBe('string');
      expect((path as string).length).toBeGreaterThan(0);
      expect(path as string).toMatch(PATH_DATA);
      expect((path as string).startsWith('M')).toBe(true);
    }
  });

  it('differ in name and in drawing', () => {
    expect(new Set(OWN_ICONS.map((definition) => definition.iconName)).size).toBe(OWN_ICONS.length);
    expect(new Set(OWN_ICONS.map((definition) => definition.icon[PATH_DATA_INDEX])).size).toBe(OWN_ICONS.length);
  });

  it('are named ear, brain and mouth', () => {
    expect(OWN_ICONS.map((definition) => definition.iconName as string)).toEqual(['kc-ear', 'kc-brain', 'kc-mouth']);
  });
});
