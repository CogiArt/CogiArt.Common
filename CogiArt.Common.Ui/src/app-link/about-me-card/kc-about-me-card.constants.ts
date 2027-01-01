// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { AboutMeChoice } from './kc-about-me-choice.interface';
import { AboutMeLook } from './kc-about-me-look.interface';
import { AboutMeTabMark } from './kc-about-me-tab-mark.type';
import { AboutMeTab } from './kc-about-me-tab.type';

export const ABOUT_ME_MAX_ROWS = 20;
/** Hobbies and interests were two fields once: theirs has room for the rows of both. */
export const ABOUT_ME_MAX_HOBBY_ROWS = 40;
export const ABOUT_ME_MAX_LABEL_LENGTH = 20;
export const HOBBY_KIND = 'hobby';
/** The kinds with several rows that a suggestion may open a first row of; the others are never suggested. */
export const ABOUT_ME_SUGGESTED_ROW_KINDS: readonly string[] = [HOBBY_KIND];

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

const text = (tab: AboutMeTab, key: string, label: string, groupKey?: string): AboutMeLook => ({
  key,
  tab,
  labelKey: PREFIX + 'field.' + label,
  control: 'text',
  groupKey,
});

const choice = (key: string, label: string, choices: readonly AboutMeChoice[]): AboutMeLook => ({
  key,
  tab: 'person',
  labelKey: PREFIX + 'field.' + label,
  control: 'choice',
  choices,
});

/** The parts of one address: a suggestion is saved by itself for all of them or for none. */
export const isAddressPart = (key: string): boolean => ABOUT_ME_LOOKS.some((look) => look.key === key && look.groupKey === ADDRESS_GROUP);

/** A sign of its own for each, so that they differ without colour. */
export const ABOUT_ME_TAB_SIGNS: Readonly<Record<AboutMeTabMark, string>> = { failed: '!', unsaved: '●', suggested: '?' };

export const ABOUT_ME_TABS: readonly AboutMeTab[] = ['person', 'address', 'work'];

/** The kinds this card knows, tab by tab in the order shown; a kind the server names beyond these is left out. */
export const ABOUT_ME_LOOKS: readonly AboutMeLook[] = [
  text('person', 'firstName', 'first-name'),
  text('person', 'lastName', 'last-name'),
  text('person', 'callName', 'call-name'),
  choice('addressForm', 'address-form', options('address', ['informal', 'formal'])),
  choice('gender', 'gender', options('gender', ['female', 'male', 'diverse'])),
  choice('birthYear', 'birth-year', [NONE, ...YEARS]),
  choice(
    'maritalStatus',
    'marital-status',
    options('marital', ['single', 'married', 'partnership', 'separated', 'divorced', 'widowed']),
  ),
  choice('child', 'child', [NONE, { value: 'unknown', labelKey: PREFIX + 'choice.year-unknown' }, ...YEARS]),
  text('address', 'street', 'street', ADDRESS_GROUP),
  text('address', 'postalCode', 'postal-code', ADDRESS_GROUP),
  text('address', 'homeTown', 'home-town', ADDRESS_GROUP),
  text('address', 'country', 'country', ADDRESS_GROUP),
  text('address', 'phone', 'phone'),
  text('work', 'occupation', 'occupation'),
  text('work', 'workPlace', 'work-place'),
  text('work', HOBBY_KIND, 'hobby'),
  { key: 'other', tab: 'work', labelKey: PREFIX + 'field.other', control: 'area' },
];
