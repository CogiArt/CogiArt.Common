// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The house's side of a sign-in that another app asks for. It holds the one request that is shown, asks the house's server about it
 * and takes the answer back the way the question came: a request from the address goes back into an address, never to the shell, and
 * the other way round. An answer belongs to its request: a late one of a replaced request rejects, and leave does nothing for an
 * answer of another request, so leave takes the very object that approve or approveFresh gave. The way through the client shell is
 * not built yet. Request and release are never stored or logged and are part of no error text.
 * @param shown - The one request, or null; a new object for every new request
 * @param held - The shown request is in use, so nothing may replace it
 * @param takeFromAddress - Reads the request from the fragment and removes it at once; false in the client shell or if malformed
 * @param hold - The page calls it once something is typed for this request; approveFresh and refuse hold by themselves
 * @param answer - What approve or approveFresh gave, or refused after refuse
 */
import { DOCUMENT } from '@angular/common';
import { HttpClient } from '@angular/common/http';
import { inject, Injectable, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { HttpStatus, KC_API_BASE, statusOf } from '../core';
import { kcShellContract } from '../core/shell/kc-shell-host.helper';
import { KcHouseAnswer } from './kc-house-answer.type';
import { kcHouseRequestOf, kcHouseWayBack } from './kc-house-fragment.helper';
import { KcHouseShown } from './kc-house-shown.interface';
import { KcHouseRoutes } from './kc-house.constants';

const NOTHING_SHOWN = 'No request is shown';
const REPLACED = 'The request was replaced';

@Injectable({ providedIn: 'root' })
export class KcHouseWayService {
  private readonly http = inject(HttpClient);
  private readonly apiBase = inject(KC_API_BASE);
  private readonly view = inject(DOCUMENT).defaultView;
  private readonly current = signal<KcHouseShown | null>(null);
  private readonly inUse = signal(false);
  private readonly answered = new WeakMap<KcHouseAnswer, KcHouseShown>();
  private refusal: { shown: KcHouseShown; returnAddress: string | null } | null = null;

  readonly shown = this.current.asReadonly();
  readonly held = this.inUse.asReadonly();

  takeFromAddress(): boolean {
    const view = this.view;
    if (view === null || kcShellContract(view) !== null || view.location.hash === '') return false;
    const request = view.location.hash.slice(1);
    view.history.replaceState(view.history.state, '', view.location.href.split('#')[0]);
    const kind = kcHouseRequestOf(request)?.kind;
    if (kind === undefined) return false;
    this.current.set({ ask: { request, way: 'browser' }, kind });
    this.inUse.set(false);
    return true;
  }

  hold(): void {
    this.inUse.set(true);
  }

  approve(): Promise<KcHouseAnswer> {
    return this.ask(KcHouseRoutes.APPROVE);
  }

  approveFresh(): Promise<KcHouseAnswer> {
    this.hold();
    return this.ask(KcHouseRoutes.APPROVE_FRESH);
  }

  async refuse(): Promise<{ returnAddress: string | null }> {
    this.hold();
    const shown = this.current();
    const said = await this.send<{ returnAddress: string | null }>(KcHouseRoutes.REFUSE, shown);
    if (shown !== null) this.refusal = { shown, returnAddress: said.returnAddress };
    return said;
  }

  leave(answer: KcHouseAnswer | 'refused'): void {
    const shown = this.current();
    const from = answer === 'refused' ? this.refusal?.shown : this.answered.get(answer);
    if (shown === null || from !== shown || !('way' in shown.ask)) return;
    const attemptId = kcHouseRequestOf(shown.ask.request)?.attemptId ?? '';
    let back: string | null = null;
    if (answer === 'refused') back = kcHouseWayBack(this.refusal?.returnAddress ?? null, attemptId, 'refused');
    else if (answer.status === 'done') {
      back = kcHouseWayBack(answer.returnAddress, attemptId, answer.restricted ? `${answer.release}.restricted` : answer.release);
    }
    if (back !== null) this.view?.location.replace(back);
  }

  private async ask(route: string): Promise<KcHouseAnswer> {
    const shown = this.current();
    let answer: KcHouseAnswer;
    try {
      answer = await this.send<KcHouseAnswer>(route, shown);
    } catch (error) {
      if (statusOf(error) !== HttpStatus.UNAUTHORIZED) throw error;
      answer = { status: 'signed-out' };
    }
    if (shown !== null) this.answered.set(answer, shown);
    return answer;
  }

  private async send<T>(route: string, shown: KcHouseShown | null): Promise<T> {
    if (shown === null) throw new Error(NOTHING_SHOWN);
    const said = await firstValueFrom(this.http.post<T>(`${this.apiBase}${route}`, shown.ask));
    if (this.current() !== shown) throw new Error(REPLACED);
    return said;
  }
}
