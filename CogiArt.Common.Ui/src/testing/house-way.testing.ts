// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * A stand-in for KcHouseWayService for the specs of the house page, provided as { provide: KcHouseWayService, useValue: fake.way }.
 * approve and approveFresh play the given answers in order: a promise delays one, an Error rejects (the owner cancelled the proof).
 * @param answers - What the house says, one for every approve or approveFresh
 * @param kind - The kind of the first request
 * @param from - browser, so takeFromAddress brings the request, or the origin the shell reports, so it is shown at once
 * @param arrive - A further request, which replaces the shown one unless that is held
 * @param expire - The shown request runs out
 */
import { signal } from '@angular/core';
import { KcHouseAnswer, KcHouseKind, KcHouseShown, KcHouseWayService } from '../house-way';

export type KcFakeHouseAnswer = KcHouseAnswer | Promise<KcHouseAnswer> | Error;

export function fakeHouseWay({ answers = [], kind = 'open', from = 'browser' }: { answers?: readonly KcFakeHouseAnswer[]; kind?: KcHouseKind; from?: string } = {}) {
  let number = 0;
  const request = (of: KcHouseKind): KcHouseShown => {
    const value = `cogiart-signin1.${'a'.repeat(32)}.${String(++number).padStart(32, '0')}.${'c'.repeat(64)}.${of}`;
    return { ask: from === 'browser' ? { request: value, way: 'browser' } : { request: value, askingOrigin: from }, kind: of };
  };
  const queue = [...answers];
  const shown = signal<KcHouseShown | null>(from === 'browser' ? null : request(kind));
  const held = signal(false);
  const calls: ('approve' | 'approveFresh' | 'refuse')[] = [];
  const left: (KcHouseAnswer | 'refused')[] = [];
  const play = async (call: 'approve' | 'approveFresh'): Promise<KcHouseAnswer> => {
    calls.push(call);
    const asked = shown();
    const answer = await (queue.shift() ?? new Error('No answer left'));
    if (answer instanceof Error) throw answer;
    if (asked === null || shown() !== asked) throw new Error('The request was replaced');
    return answer;
  };
  const way: Pick<KcHouseWayService, 'shown' | 'held' | 'takeFromAddress' | 'hold' | 'approve' | 'approveFresh' | 'refuse' | 'leave'> = {
    shown: shown.asReadonly(),
    held: held.asReadonly(),
    takeFromAddress: () => {
      if (from !== 'browser') return false;
      shown.set(request(kind));
      return true;
    },
    hold: () => held.set(true),
    approve: () => play('approve'),
    approveFresh: () => {
      held.set(true);
      return play('approveFresh');
    },
    refuse: async () => {
      held.set(true);
      calls.push('refuse');
      return { returnAddress: 'https://app.example/from-house' };
    },
    leave: (answer) => void left.push(answer),
  };
  const arrive = (of: KcHouseKind): boolean => {
    if (held()) return false;
    shown.set(request(of));
    return true;
  };
  return { way, calls, left, arrive, expire: () => shown.set(null) };
}
