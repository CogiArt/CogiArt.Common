// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { COMMAND_ICONS } from './command-icons.constants';

const BAR_KEYS = ['grip', 'fold', 'send', 'stop', 'conversation', 'microphone'] as const;

describe('the command icon vocabulary', () => {
  it('has the bar commands', () => {
    const icons = COMMAND_ICONS as Record<string, unknown>;
    expect(BAR_KEYS.filter((key) => icons[key] === undefined)).toEqual([]);
  });

  it('never uses one symbol for two meanings', () => {
    const names = Object.values(COMMAND_ICONS).map((icon) => icon.iconName);
    expect(new Set(names).size).toBe(names.length);
  });
});
