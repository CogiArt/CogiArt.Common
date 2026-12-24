// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * A stand-in for KcHouseWayService for the specs of the house page, provided as { provide: KcHouseWayService, useValue: fake.way }.
 * It is the service itself with a house, an address, a router and a clock of its own, so it behaves as the service does. approve and
 * approveFresh play the given answers in order: a promise delays one, an Error or an HttpErrorResponse rejects with that very
 * object (a cancelled proof is the house's 403 with its proof header, signed out a 401, no network status 0).
 * @param answers - What the house says, one for every approve or approveFresh
 * @param kind - The kind of the first request
 * @param from - browser: the address holds a request for takeFromAddress; nothing: the address holds none; or the origin the client
 * shell reports, so the request is shown at once
 * @param restricted - The house session is from a recovery or emergency code
 * @param calls - What was asked of the house
 * @param left - What leave acted on
 * @param arrive - A further request; false when the service does not take it
 * @param expire - The five minutes pass
 */
import { DOCUMENT } from '@angular/common';
import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { Injector, runInInjectionContext } from '@angular/core';
import { Router } from '@angular/router';
import { defer, Observable } from 'rxjs';
import { SessionStateService } from '../auth/shared/session-state.service';
import { KC_API_BASE } from '../core';
import { KcHouseAnswer } from '../house-way/kc-house-answer.type';
import { KC_HOUSE_CLOCK } from '../house-way/kc-house-clock.token';
import { KcHouseClock } from '../house-way/kc-house-clock.type';
import { KcHouseKind } from '../house-way/kc-house-kind.type';
import { KcHouseWayService } from '../house-way/kc-house-way.service';
import { KcHouseRoutes } from '../house-way/kc-house.constants';

export type KcFakeHouseAnswer = KcHouseAnswer | Promise<KcHouseAnswer> | Error | HttpErrorResponse;

const RETURN_ADDRESS = 'https://app.example/from-house';

export function fakeHouseWay({
  answers = [],
  kind = 'open',
  from = 'browser',
  restricted = false,
}: { answers?: readonly KcFakeHouseAnswer[]; kind?: KcHouseKind; from?: string; restricted?: boolean } = {}) {
  let number = 0;
  let replaced = 0;
  let due: (() => void) | null = null;
  const request = (of: KcHouseKind): string => `cogiart-signin1.${'a'.repeat(32)}.${String(++number).padStart(32, '0')}.${'c'.repeat(64)}.${of}`;
  const location = { hash: from === 'browser' ? `#${request(kind)}` : '', href: 'https://house.example/allow', replace: () => void replaced++ };
  const history = { state: null, replaceState: () => (location.hash = '') };
  const calls: ('approve' | 'approveFresh' | 'refuse')[] = [];
  const left: (KcHouseAnswer | 'refused')[] = [];

  const post = (url: string): Observable<unknown> =>
    defer(async () => {
      if (url === KcHouseRoutes.REFUSE) {
        calls.push('refuse');
        return { returnAddress: RETURN_ADDRESS };
      }
      calls.push(url === KcHouseRoutes.APPROVE ? 'approve' : 'approveFresh');
      // The answers are read at the call, so a spec may add to them later.
      const answer = await ((answers[calls.filter((call) => call !== 'refuse').length - 1]) ?? new Error('No answer left'));
      if (answer instanceof Error || answer instanceof HttpErrorResponse) throw answer;
      return answer;
    });

  const clock: KcHouseClock = (run) => {
    due = run;
    return () => (due = null);
  };
  const router = { url: '/allow', currentNavigation: () => null, parseUrl: () => ({ fragment: null }), navigateByUrl: () => Promise.resolve(true) };
  const injector = Injector.create({
    providers: [
      { provide: HttpClient, useValue: { post } },
      { provide: KC_API_BASE, useValue: '' },
      { provide: DOCUMENT, useValue: { defaultView: { location, history } } },
      { provide: Router, useValue: router },
      { provide: KC_HOUSE_CLOCK, useValue: clock },
      { provide: SessionStateService, useValue: { state: () => ({ recoveryRestricted: restricted }) } },
    ],
  });
  const way = runInInjectionContext(injector, () => new KcHouseWayService());
  const leave = way.leave.bind(way);
  way.leave = (answer) => {
    const before = replaced;
    leave(answer);
    if (replaced > before) left.push(answer);
  };
  const handOver = (of: KcHouseKind, origin: string): boolean => way.handOver(request(of), origin, () => undefined);
  if (from !== 'browser' && from !== 'nothing') handOver(kind, from);

  const arrive = (of: KcHouseKind, origin = from): boolean => {
    if (origin !== 'browser' && origin !== 'nothing') return handOver(of, origin);
    location.hash = `#${request(of)}`;
    return way.takeFromAddress();
  };
  const expire = (): void => due?.();
  return { way, calls, left, arrive, expire };
}
