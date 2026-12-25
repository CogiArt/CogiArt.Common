// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The entries in the order every app shows them: the apps by the order of the known roles and then by name, the house last.
 * @param own - The app this page belongs to; its role comes from the app itself
 * @param entries - The other apps and the house
 * @param inSettings - The page is the settings, so another app opens at its settings too
 */
import { KC_BAR_ROLE_STYLES } from '../../bar/kc-bar-role.constants';
import { KcIconSettingComponent } from '../icons/kc-icon-setting.component';
import { KcAppEntry } from './kc-app-entry.interface';
import { KcAppSwitcherItem } from './kc-app-switcher-item.interface';
import { KC_HOUSE_ROLE, KC_SWITCH_SETTINGS_PATH, KC_SWITCH_START_PATH, KC_UNNAMED_APP_LETTER } from './kc-app-switcher.constants';

type KnownRole = keyof typeof KC_BAR_ROLE_STYLES;

const ROLE_ORDER = Object.keys(KC_BAR_ROLE_STYLES);
const OWN_ID = 'own';

const isKnownRole = (role: string | null): role is KnownRole => role !== null && Object.hasOwn(KC_BAR_ROLE_STYLES, role);

const rankOf = (role: string | null): number => (isKnownRole(role) ? ROLE_ORDER.indexOf(role) : ROLE_ORDER.length);

const sorted = (apps: readonly { role: string | null; item: KcAppSwitcherItem }[]): readonly KcAppSwitcherItem[] =>
  [...apps]
    .sort((left, right) => rankOf(left.role) - rankOf(right.role) || left.item.name.localeCompare(right.item.name))
    .map(({ item }) => item);

const letterOf = (name: string): string => Array.from(name.trim())[0]?.toLocaleUpperCase() ?? KC_UNNAMED_APP_LETTER;

function itemOf(entry: KcAppEntry, inSettings: boolean): KcAppSwitcherItem {
  const house = entry.role === KC_HOUSE_ROLE;
  const style = isKnownRole(entry.role) ? KC_BAR_ROLE_STYLES[entry.role] : null;
  return {
    id: entry.origin,
    name: entry.name,
    current: false,
    house,
    icon: house ? KcIconSettingComponent : (style?.icon ?? null),
    letter: letterOf(entry.name),
    styleClass: style?.stripeClass ?? '',
    route: null,
    href: entry.origin + (house || inSettings ? KC_SWITCH_SETTINGS_PATH : KC_SWITCH_START_PATH),
  };
}

export function kcAppSwitcherItems(
  own: Pick<KcAppEntry, 'name' | 'role'>,
  entries: readonly KcAppEntry[],
  inSettings: boolean,
): readonly KcAppSwitcherItem[] {
  const apps = sorted([
    { role: own.role, item: { ...itemOf({ ...own, origin: '' }, false), id: OWN_ID, current: true, href: '' } },
    ...entries.filter((entry) => entry.role !== KC_HOUSE_ROLE).map((entry) => ({ role: entry.role, item: itemOf(entry, inSettings) })),
  ]);
  const house = entries.filter((entry) => entry.role === KC_HOUSE_ROLE).map((entry) => itemOf(entry, inSettings));
  return [...apps, ...house];
}

/**
 * The same entries on a page of the house: no app is the own one, and the house is marked on its settings only.
 * @param name - The name of the house
 * @param entries - The apps connected to it
 * @param inSettings - The page is the shared settings
 * @param settingsPath - The route of the shared settings
 */
export function kcHouseSwitcherItems(
  name: string,
  entries: readonly KcAppEntry[],
  inSettings: boolean,
  settingsPath: string,
): readonly KcAppSwitcherItem[] {
  const house = { ...itemOf({ name, role: KC_HOUSE_ROLE, origin: '' }, inSettings), id: OWN_ID, current: inSettings, route: settingsPath, href: '' };
  return [...sorted(entries.map((entry) => ({ role: entry.role, item: itemOf(entry, inSettings) }))), house];
}
