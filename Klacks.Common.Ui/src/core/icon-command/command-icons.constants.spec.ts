// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { COMMAND_ICONS } from './command-icons.constants';

const ROLE_KEYS = ['roleListen', 'roleWrite', 'roleConduct'] as const;
const BAR_KEYS = ['grip', 'fold', 'send', 'stop', 'conversation', 'microphone'] as const;

describe('the command icon vocabulary', () => {
  it('has the role icons and the bar commands', () => {
    const icons = COMMAND_ICONS as Record<string, unknown>;
    expect([...ROLE_KEYS, ...BAR_KEYS].filter((key) => icons[key] === undefined)).toEqual([]);
  });

  it('gives each of the three roles a symbol of its own', () => {
    const names = ROLE_KEYS.map((key) => (COMMAND_ICONS as Record<string, { iconName: string }>)[key]?.iconName);
    expect(new Set(names).size).toBe(ROLE_KEYS.length);
  });

  it('never uses one symbol for two meanings', () => {
    const names = Object.values(COMMAND_ICONS).map((icon) => icon.iconName);
    expect(new Set(names).size).toBe(names.length);
  });
});
