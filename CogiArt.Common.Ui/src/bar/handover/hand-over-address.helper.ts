// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Builds the address that hands text over to another bar and checks the limits before it is loaded. The client shell knows three
 * origins only, so heard text leaves as foreign text.
 * @param id - The id of this attempt
 * @param to - The role that shall take the text
 * @param mode - send submits it there, move appends it to that field
 * @param runs - Ordered runs of the text
 * @param origin - The origin of this page; the address limit counts the whole address
 */
import { KcShellHandOverModeName } from '../../core';
import { KcShellRun } from '../../core/shell/kc-shell-run.interface';
import { KcBarRoleName } from '../kc-bar-role.type';
import { KC_BAR_ORIGIN_TRUST } from '../provenance/kc-bar-origin-trust.constants';
import { KcBarOrigin } from '../provenance/kc-bar-origin.constants';
import { KcBarOrigin as KcBarOriginType } from '../provenance/kc-bar-origin.type';
import { runsText } from '../provenance/kc-bar-run-text.helper';
import { KcBarRun } from '../provenance/kc-bar-run.interface';
import { KC_HANDOVER_MAX_ADDRESS, KC_HANDOVER_MAX_RUNS, KC_HANDOVER_MAX_UNITS, KC_HANDOVER_PATH } from './kc-hand-over.constants';

const ENDS_WITH_HIGH_SURROGATE = /[\uD800-\uDBFF]$/;
const STARTS_WITH_LOW_SURROGATE = /^[\uDC00-\uDFFF]/;
const SHELL_ORIGIN: Readonly<Record<KcBarOriginType, KcShellRun['origin']>> = {
  [KcBarOrigin.TYPED]: KcBarOrigin.TYPED,
  [KcBarOrigin.DICTATED]: KcBarOrigin.DICTATED,
  [KcBarOrigin.HEARD]: KcBarOrigin.FOREIGN,
  [KcBarOrigin.FOREIGN]: KcBarOrigin.FOREIGN,
};

export function joinSplitCharacters(runs: readonly KcBarRun[]): KcBarRun[] {
  const joined = runs.map((run) => ({ origin: run.origin, text: run.text }));
  for (let index = 1; index < joined.length; index++) {
    const before = joined[index - 1];
    const after = joined[index];
    if (!ENDS_WITH_HIGH_SURROGATE.test(before.text) || !STARTS_WITH_LOW_SURROGATE.test(after.text)) continue;
    if (KC_BAR_ORIGIN_TRUST[before.origin] <= KC_BAR_ORIGIN_TRUST[after.origin]) {
      before.text += after.text.slice(0, 1);
      after.text = after.text.slice(1);
    } else {
      after.text = before.text.slice(-1) + after.text;
      before.text = before.text.slice(0, -1);
    }
  }
  return joined.filter((run) => run.text !== '');
}

export function handOverAddress(id: string, to: KcBarRoleName, mode: KcShellHandOverModeName, runs: readonly KcBarRun[]): string {
  const shellRuns: readonly KcShellRun[] = joinSplitCharacters(runs).map((run) => ({ origin: SHELL_ORIGIN[run.origin], text: run.text }));
  const payload = { id, to, mode, runs: shellRuns };
  return `${KC_HANDOVER_PATH}#${encodeURIComponent(JSON.stringify(payload))}`;
}

export function withinHandOverLimits(runs: readonly KcBarRun[], address: string, origin: string): boolean {
  const units = runsText(runs).length;
  return (
    units > 0 &&
    units <= KC_HANDOVER_MAX_UNITS &&
    runs.length <= KC_HANDOVER_MAX_RUNS &&
    origin.length + address.length <= KC_HANDOVER_MAX_ADDRESS
  );
}
