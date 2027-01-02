// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Turns what the shell posted into a typed message, or null for anything this page does not know. Unknown fields are dropped;
 * a role this page does not know is null in a message and the message is kept, its entry in the list of
 * roles stays with its reported name; an origin this page does not know counts as Foreign, never as the owner's words.
 * @param data - The data of the message event
 */
import { KC_SHELL_ITEM_PAGE, KC_SHELL_ITEM_PATTERN } from './kc-shell-item.constants';
import { KC_SHELL_PROTOCOL } from './kc-shell-bridge.constants';
import {
  KC_SHELL_FAILED,
  KcShellHandOverMode,
  KcShellHandOverStatus,
  KcShellMessageType,
  KcShellOrigin,
  KcShellPage,
  KcShellRoleState,
  KC_SHELL_HOME,
  KcShellSignInMode,
  KcShellSignInStatus,
  KcShellShowStatus,
} from './kc-shell-message.constants';
import { KcShellMessage } from './kc-shell-message.type';
import { isKcShellAppRole } from './kc-shell-app-role.helper';
import { kcShellNavItem } from './kc-shell-nav-item.helper';
import { KcShellNavItem } from './kc-shell-nav-item.interface';
import { KC_SHELL_NAV_NAME_PATTERN } from './kc-shell-nav.constants';
import { KcShellPlaceName } from './kc-shell-place-name.type';
import { KcShellRoleName } from './kc-shell-role-name.type';
import { KcShellRole } from './kc-shell-role.interface';
import { KcShellRun } from './kc-shell-run.interface';
import { isSignInRef, isSignInRelease, isSignInRequest } from './kc-shell-sign-in-value.helper';

type Fields = Readonly<Record<string, unknown>>;

const ORIGINS: ReadonlySet<unknown> = new Set(Object.values(KcShellOrigin));

const isFields = (value: unknown): value is Fields => typeof value === 'object' && value !== null;
const isPlace = (value: unknown): value is KcShellPlaceName => value === KC_SHELL_HOME || isKcShellAppRole(value);
const roleOrNull = (value: unknown): KcShellRoleName | null => (isKcShellAppRole(value) ? value : null);
const placeOrNull = (value: unknown): KcShellPlaceName | null => (isPlace(value) ? value : null);
const isId = (value: unknown): value is string => typeof value === 'string' && value !== '';
const textOrNull = (value: unknown): string | null => (typeof value === 'string' ? value : null);

function roleOf(entry: unknown): KcShellRole[] {
  if (!isFields(entry)) return [];
  const { role, name, state, handover } = entry;
  const known = isId(role) && role !== KC_SHELL_HOME && typeof name === 'string' && (state === KcShellRoleState.ANSWERS || state === KcShellRoleState.SILENT) && typeof handover === 'boolean';
  return known ? [{ role, name, state, handover }] : [];
}

function runsOf(value: unknown): KcShellRun[] | null {
  if (!Array.isArray(value)) return null;
  const runs: KcShellRun[] = [];
  for (const entry of value) {
    if (!isFields(entry) || typeof entry['text'] !== 'string') return null;
    const origin = ORIGINS.has(entry['origin']) ? (entry['origin'] as KcShellRun['origin']) : KcShellOrigin.FOREIGN;
    runs.push({ origin, text: entry['text'] });
  }
  return runs;
}

/** What a frame is asked to open (contract 2 §11.2); anything it does not know exactly is no message. */
function frameOpenOf({ role, page, item }: Fields): KcShellMessage | null {
  if (!isKcShellAppRole(role)) return null;
  if (page === KC_SHELL_ITEM_PAGE) {
    return typeof item === 'string' && KC_SHELL_ITEM_PATTERN.test(item) ? { type: 'frame-open', role, page, item } : null;
  }
  return page === 'start' || page === KcShellPage.SETTINGS || page === KcShellPage.PROFILE ? { type: 'frame-open', role, page } : null;
}

export function parseShellMessage(data: unknown): KcShellMessage | null {
  if (!isFields(data) || data['kc'] !== KC_SHELL_PROTOCOL) return null;
  const { type, id, self, from, to, mode, status, page, section, role, theme, language } = data;
  switch (type) {
    case KcShellMessageType.FOLDED:
      return { type };
    case KcShellMessageType.FRONT:
      return isKcShellAppRole(role) ? { type, role } : null;
    case KcShellMessageType.SHOW:
      return isKcShellAppRole(role) && typeof page === 'string' && KC_SHELL_NAV_NAME_PATTERN.test(page) ? { type, role, page } : null;
    case KcShellMessageType.SHOW_RESULT:
      return status === KcShellShowStatus.SHOWN || status === KcShellShowStatus.REFUSED ? { type, role: textOrNull(role), page: textOrNull(page), status, reason: textOrNull(data['reason']) } : null;
    case KcShellMessageType.MICROPHONE: {
      const { on, withinMs } = data;
      return typeof on === 'boolean' && typeof withinMs === 'number' && Number.isInteger(withinMs) && withinMs > 0 ? { type, on, withinMs } : null;
    }
    case KcShellMessageType.APPEARANCE:
      return typeof theme === 'string' && typeof language === 'string' ? { type, theme, language } : null;
    case KcShellMessageType.ROLES:
      return Array.isArray(data['roles']) ? { type, self: placeOrNull(self), roles: data['roles'].flatMap(roleOf) } : null;
    case KcShellMessageType.SIGN_IN_REQUEST: {
      const { ref, request, origin } = data;
      if (!isSignInRef(ref) || (mode !== KcShellSignInMode.SILENT && mode !== KcShellSignInMode.VISIBLE) || !isSignInRequest(request)) return null;
      return { type, ref, from: roleOrNull(from), mode, request, ...(typeof origin === 'string' ? { origin } : {}) };
    }
    case KcShellMessageType.SIGN_IN_RESULT: {
      const { release } = data;
      if (status === KcShellSignInStatus.DONE) return isSignInRelease(release) ? { type, status, release } : null;
      if (status === KcShellSignInStatus.SIGNED_OUT || status === KcShellSignInStatus.REFUSED) return { type, status };
      return status === KcShellSignInStatus.FAILED ? { type, role: textOrNull(role), page: textOrNull(page), status, reason: textOrNull(data['reason']) } : null;
    }
    case KcShellMessageType.CONFIRM_RESULT:
      return isId(id) && typeof status === 'string' ? { type, id, status } : null;
    case KcShellMessageType.SIGNED_OUT:
      return isSignInRef(data['ref']) ? { type, ref: data['ref'] } : null;
    case KcShellMessageType.HANDOVER: {
      const runs = runsOf(data['runs']);
      if (!isId(id) || (mode !== KcShellHandOverMode.SEND && mode !== KcShellHandOverMode.MOVE) || runs === null) return null;
      return { type, id, from: roleOrNull(from), mode, provenOnThisPc: data['provenOnThisPc'] === true, runs };
    }
    case KcShellMessageType.HANDOVER_COMMIT:
      return isId(id) ? { type, id } : null;
    case KcShellMessageType.HANDOVER_RESULT:
      return isId(id) && (status === KcShellHandOverStatus.TAKEN || status === KcShellHandOverStatus.REFUSED) ? { type, id, status, reason: textOrNull(data['reason']) } : null;
    case KcShellMessageType.OPEN: {
      if (role !== undefined) return frameOpenOf(data);
      const top = data['top'];
      if (page === KC_SHELL_ITEM_PAGE) {
        const item = data['item'];
        return typeof item === 'string' && KC_SHELL_ITEM_PATTERN.test(item) ? { type, page, section: roleOrNull(section), item } : null;
      }
      if ((page !== KcShellPage.SETTINGS && page !== KcShellPage.PROFILE) || !Number.isInteger(top)) return null;
      return { type, page, section: roleOrNull(section), top: top as number };
    }
    case KcShellMessageType.OPEN_RESULT:
      return status === KC_SHELL_FAILED ? { type, role: placeOrNull(role), status, reason: textOrNull(data['reason']) } : null;
    case KcShellMessageType.SWITCH_RESULT:
      return status === KC_SHELL_FAILED ? { type, to: roleOrNull(to), status, reason: textOrNull(data['reason']) } : null;
    case KcShellMessageType.NAV: {
      const { items } = data;
      if ((page !== KcShellPage.SETTINGS && page !== KcShellPage.PROFILE) || !Array.isArray(items)) return null;
      return { type, role: isId(role) && role !== KC_SHELL_HOME ? role : null, page, items: items.map(kcShellNavItem).filter((item): item is KcShellNavItem => item !== null) };
    }
    case KcShellMessageType.NAV_OPEN:
      return typeof id === 'string' && KC_SHELL_NAV_NAME_PATTERN.test(id) ? { type, id } : null;
    default:
      return null;
  }
}
