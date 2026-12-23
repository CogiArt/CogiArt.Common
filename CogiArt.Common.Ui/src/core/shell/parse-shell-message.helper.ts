// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Turns what the shell posted into a typed message, or null for anything this page does not know. Unknown fields are dropped;
 * an origin this page does not know counts as Foreign, never as the owner's words.
 * @param data - The data of the message event
 */
import { KC_SHELL_PROTOCOL } from './kc-shell-bridge.constants';
import {
  KC_SHELL_FAILED,
  KcShellHandOverMode,
  KcShellHandOverStatus,
  KcShellMessageType,
  KcShellOrigin,
  KcShellPage,
  KcShellRoleNames,
  KcShellRoleState,
  KcShellSignInMode,
  KcShellSignInStatus,
} from './kc-shell-message.constants';
import { KcShellMessage } from './kc-shell-message.type';
import { KcShellRoleName } from './kc-shell-role-name.type';
import { KcShellRole } from './kc-shell-role.interface';
import { KcShellRun } from './kc-shell-run.interface';
import { isSignInRef, isSignInRelease, isSignInRequest } from './kc-shell-sign-in-value.helper';

type Fields = Readonly<Record<string, unknown>>;

const ROLE_NAMES: ReadonlySet<unknown> = new Set(Object.values(KcShellRoleNames));
const ORIGINS: ReadonlySet<unknown> = new Set(Object.values(KcShellOrigin));

const isFields = (value: unknown): value is Fields => typeof value === 'object' && value !== null;
const isRole = (value: unknown): value is KcShellRoleName => ROLE_NAMES.has(value);
const isId = (value: unknown): value is string => typeof value === 'string' && value !== '';
const textOrNull = (value: unknown): string | null => (typeof value === 'string' ? value : null);

function roleOf(entry: unknown): KcShellRole[] {
  if (!isFields(entry)) return [];
  const { role, name, state, handover } = entry;
  const known = isRole(role) && typeof name === 'string' && (state === KcShellRoleState.ANSWERS || state === KcShellRoleState.SILENT) && typeof handover === 'boolean';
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

export function parseShellMessage(data: unknown): KcShellMessage | null {
  if (!isFields(data) || data['kc'] !== KC_SHELL_PROTOCOL) return null;
  const { type, id, self, from, to, mode, status, page, section, role, theme, language } = data;
  switch (type) {
    case KcShellMessageType.FOLDED:
      return { type };
    case KcShellMessageType.APPEARANCE:
      return typeof theme === 'string' && typeof language === 'string' ? { type, theme, language } : null;
    case KcShellMessageType.ROLES:
      return isRole(self) && Array.isArray(data['roles']) ? { type, self, roles: data['roles'].flatMap(roleOf) } : null;
    case KcShellMessageType.SIGN_IN_REQUEST: {
      const { ref, request } = data;
      if (!isSignInRef(ref) || !isRole(from) || (mode !== KcShellSignInMode.SILENT && mode !== KcShellSignInMode.VISIBLE) || !isSignInRequest(request)) return null;
      return { type, ref, from, mode, request };
    }
    case KcShellMessageType.SIGN_IN_RESULT: {
      const { release } = data;
      if (status === KcShellSignInStatus.DONE) return isSignInRelease(release) ? { type, status, release } : null;
      if (status === KcShellSignInStatus.SIGNED_OUT || status === KcShellSignInStatus.REFUSED) return { type, status };
      return status === KcShellSignInStatus.FAILED ? { type, status, reason: textOrNull(data['reason']) } : null;
    }
    case KcShellMessageType.SIGNED_OUT:
      return isSignInRef(data['ref']) ? { type, ref: data['ref'] } : null;
    case KcShellMessageType.HANDOVER: {
      const runs = runsOf(data['runs']);
      if (!isId(id) || !isRole(from) || (mode !== KcShellHandOverMode.SEND && mode !== KcShellHandOverMode.MOVE) || runs === null) return null;
      return { type, id, from, mode, provenOnThisPc: data['provenOnThisPc'] === true, runs };
    }
    case KcShellMessageType.HANDOVER_COMMIT:
      return isId(id) ? { type, id } : null;
    case KcShellMessageType.HANDOVER_RESULT:
      return isId(id) && (status === KcShellHandOverStatus.TAKEN || status === KcShellHandOverStatus.REFUSED) ? { type, id, status, reason: textOrNull(data['reason']) } : null;
    case KcShellMessageType.OPEN: {
      const top = data['top'];
      if ((page !== KcShellPage.SETTINGS && page !== KcShellPage.PROFILE) || !isRole(section) || !Number.isInteger(top)) return null;
      return { type, page, section, top: top as number };
    }
    case KcShellMessageType.OPEN_RESULT:
      return isRole(role) && status === KC_SHELL_FAILED ? { type, role, status, reason: textOrNull(data['reason']) } : null;
    case KcShellMessageType.SWITCH_RESULT:
      return (isRole(to) || to === '') && status === KC_SHELL_FAILED ? { type, to: isRole(to) ? to : null, status, reason: textOrNull(data['reason']) } : null;
    default:
      return null;
  }
}
