// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The house's side of a sign-in that another app asks for. It holds the one request that is shown, asks the house's server about it
 * and takes the answer back the way the question came: a request from the address goes back into an address, never to the shell, and
 * the other way round. In the browser nothing replaces an unanswered request. A request handed over by the client shell is replaced
 * only by a newer one of the same asking origin, and only while it is not held (the hand-over itself is not built yet, nor is the
 * answer to the shell). A request expires 5 minutes after it was taken, unless done or refused answered it before; the server's own times decide in any case. An answer belongs
 * to its request: the promise of a replaced or expired one rejects, and leave takes the very object that approve or approveFresh
 * gave. A failed call rejects with the HttpErrorResponse as it came, status and headers included, so the page tells a cancelled
 * proof, a 401 and a network failure apart. Request and release are never stored or logged and are part of no error text.
 * @param shown - The one request, or null; a new object for every new request
 * @param held - The shown request is in use; ends with the answer (done, refused, paused, or that of refuse) or with expiry
 * @param expired - The last request ran out; false again with a new one
 * @param takeFromAddress - Reads and removes the fragment (see kcTakeFragment for when to call it); false in the client shell, if
 * malformed, or while an unanswered request is shown
 * @param hold - The page calls it at the first character typed for this request; approveFresh and refuse hold by themselves
 * @param answer - What approve or approveFresh gave, or refused after refuse
 */
import { DOCUMENT } from '@angular/common';
import { HttpClient } from '@angular/common/http';
import { inject, Injectable, signal } from '@angular/core';
import { Router } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { KC_API_BASE } from '../core';
import { kcShellContract } from '../core/shell/kc-shell-host.helper';
import { KcHouseAnswer } from './kc-house-answer.type';
import { KC_HOUSE_CLOCK } from './kc-house-clock.token';
import { isKcHouseRelease, kcHouseRequestOf, kcHouseWayBack } from './kc-house-fragment.helper';
import { KcHouseShown } from './kc-house-shown.interface';
import { KC_HOUSE_REQUEST_MS, KcHouseRoutes } from './kc-house.constants';
import { kcTakeFragment } from './kc-take-fragment.helper';

const NOTHING_SHOWN = 'No request is shown';
const GONE = 'The request was replaced or has expired';
const FINAL: ReadonlySet<KcHouseAnswer['status']> = new Set(['done', 'refused', 'paused']);

@Injectable({ providedIn: 'root' })
export class KcHouseWayService {
  private readonly http = inject(HttpClient);
  private readonly apiBase = inject(KC_API_BASE);
  private readonly view = inject(DOCUMENT).defaultView;
  private readonly router = inject(Router);
  private readonly clock = inject(KC_HOUSE_CLOCK);
  private readonly current = signal<KcHouseShown | null>(null);
  private readonly inUse = signal(false);
  private readonly ranOut = signal(false);
  private readonly answered = new WeakMap<KcHouseAnswer, KcHouseShown>();
  private refusal: { shown: KcHouseShown; returnAddress: string | null } | null = null;
  private done: KcHouseShown | null = null;
  private stopClock: () => void = () => undefined;

  readonly shown = this.current.asReadonly();
  readonly held = this.inUse.asReadonly();
  readonly expired = this.ranOut.asReadonly();

  takeFromAddress(): boolean {
    const view = this.view;
    if (view === null) return false;
    const request = kcTakeFragment(view, this.router);
    const kind = kcHouseRequestOf(request)?.kind;
    if (kind === undefined || kcShellContract(view) !== null || this.unanswered()) return false;
    this.show({ ask: { request, way: 'browser' }, kind });
    return true;
  }

  hold(): void {
    if (this.current() === null) return;
    this.done = null;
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
    if (shown !== null) {
      this.refusal = { shown, returnAddress: said.returnAddress };
      this.settle(shown, 'refused');
    }
    return said;
  }

  leave(answer: KcHouseAnswer | 'refused'): void {
    const shown = this.current();
    const from = answer === 'refused' ? this.refusal?.shown : this.answered.get(answer);
    if (shown === null || from !== shown || !('way' in shown.ask)) return;
    const attemptId = kcHouseRequestOf(shown.ask.request)?.attemptId ?? '';
    let back: string | null = null;
    if (answer === 'refused') back = kcHouseWayBack(this.refusal?.returnAddress ?? null, attemptId, 'refused');
    else if (answer.status === 'done' && isKcHouseRelease(answer.release)) {
      back = kcHouseWayBack(answer.returnAddress, attemptId, answer.restricted ? `${answer.release}.restricted` : answer.release);
    }
    if (back !== null) this.view?.location.replace(back);
  }

  /** A request the client shell hands over, with the origin the shell reports; false when it may not take the place of the shown one. */
  protected arrive(request: string, askingOrigin: string): boolean {
    const kind = kcHouseRequestOf(request)?.kind;
    const shown = this.current();
    const sameAsker = shown !== null && 'askingOrigin' in shown.ask && shown.ask.askingOrigin === askingOrigin;
    if (kind === undefined || (this.unanswered() && (this.inUse() || !sameAsker))) return false;
    this.show({ ask: { request, askingOrigin }, kind });
    return true;
  }

  private unanswered(): boolean {
    return this.current() !== null && this.current() !== this.done;
  }

  private show(shown: KcHouseShown): void {
    this.stopClock();
    this.current.set(shown);
    this.inUse.set(false);
    this.ranOut.set(false);
    this.stopClock = this.clock(() => {
      this.current.set(null);
      this.inUse.set(false);
      this.ranOut.set(true);
    }, KC_HOUSE_REQUEST_MS);
  }

  /** After done or refused the clock stops, so that expired never covers a final answer; after paused it runs on. */
  private settle(shown: KcHouseShown, status: KcHouseAnswer['status'] | 'refused'): void {
    if (status !== 'paused') this.stopClock();
    this.done = shown;
    this.inUse.set(false);
  }

  private async ask(route: string): Promise<KcHouseAnswer> {
    const shown = this.current();
    this.done = null;
    const answer = await this.send<KcHouseAnswer>(route, shown);
    if (shown !== null) {
      this.answered.set(answer, shown);
      if (FINAL.has(answer.status)) this.settle(shown, answer.status);
    }
    return answer;
  }

  private async send<T>(route: string, shown: KcHouseShown | null): Promise<T> {
    if (shown === null) throw new Error(NOTHING_SHOWN);
    const said = await firstValueFrom(this.http.post<T>(`${this.apiBase}${route}`, shown.ask));
    if (this.current() !== shown) throw new Error(GONE);
    return said;
  }
}
