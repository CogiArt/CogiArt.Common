// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { AboutMeChoice } from './kc-about-me-choice.interface';
import { AboutMeLook } from './kc-about-me-look.interface';

export const ABOUT_ME_MAX_ROWS = 20;
export const ABOUT_ME_MAX_LABEL_LENGTH = 20;
/** The kinds with several rows that a suggestion may open a first row of; the others are never suggested. */
export const ABOUT_ME_SUGGESTED_ROW_KINDS: readonly string[] = ['hobby', 'interest'];

const EARLIEST_YEAR = 1900;
const PREFIX = 'app-link.about-me.';
const ADDRESS_GROUP = PREFIX + 'group.address';
const NONE: AboutMeChoice = { value: '', labelKey: PREFIX + 'choice.none' };

const options = (group: string, values: readonly string[]): readonly AboutMeChoice[] => [
  NONE,
  ...values.map((value) => ({ value, labelKey: `${PREFIX}${group}.${value}` })),
];

const latestYear = new Date().getFullYear();
const YEARS: readonly AboutMeChoice[] = Array.from({ length: latestYear - EARLIEST_YEAR + 1 }, (_, index) => ({
  value: String(latestYear - index),
}));

const text = (key: string, label: string, groupKey?: string): AboutMeLook => ({
  key,
  labelKey: PREFIX + 'field.' + label,
  control: 'text',
  groupKey,
});

const choice = (key: string, label: string, choices: readonly AboutMeChoice[]): AboutMeLook => ({
  key,
  labelKey: PREFIX + 'field.' + label,
  control: 'choice',
  choices,
});

/** The parts of one address: a suggestion is saved by itself for all of them or for none. */
export const isAddressPart = (key: string): boolean => ABOUT_ME_LOOKS.some((look) => look.key === key && look.groupKey === ADDRESS_GROUP);

/** The kinds this card knows, in the order shown; a kind the server names beyond these is left out. */
export const ABOUT_ME_LOOKS: readonly AboutMeLook[] = [
  text('callName', 'call-name'),
  choice('addressForm', 'address-form', options('address', ['informal', 'formal'])),
  choice('gender', 'gender', options('gender', ['female', 'male', 'diverse'])),
  choice('birthYear', 'birth-year', [NONE, ...YEARS]),
  text('street', 'street', ADDRESS_GROUP),
  text('postalCode', 'postal-code', ADDRESS_GROUP),
  text('homeTown', 'home-town', ADDRESS_GROUP),
  text('country', 'country', ADDRESS_GROUP),
  text('phone', 'phone'),
  text('workPlace', 'work-place'),
  text('occupation', 'occupation'),
  choice(
    'maritalStatus',
    'marital-status',
    options('marital', ['single', 'married', 'partnership', 'separated', 'divorced', 'widowed']),
  ),
  choice('child', 'child', [NONE, { value: 'unknown', labelKey: PREFIX + 'choice.year-unknown' }, ...YEARS]),
  text('hobby', 'hobby'),
  text('interest', 'interest'),
  { key: 'other', labelKey: PREFIX + 'field.other', control: 'area' },
];
