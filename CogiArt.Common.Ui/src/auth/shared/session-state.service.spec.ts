// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpErrorResponse } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { NEVER, Observable, of, Subject, throwError } from 'rxjs';
import { KC_SIGN_OUT_WAIT_MS } from '../linked-sign-in/kc-shell-sign-out.constants';
import { KcSessionEndService } from '../../core';
import { DataAuthService } from './data-auth.service';
import { SessionState } from './session-state.interface';
import { SessionStateService } from './session-state.service';

const state = (name: string): SessionState => ({ state: name }) as SessionState;
const failure = (status: number): Observable<never> => throwError(() => new HttpErrorResponse({ status }));

describe('SessionStateService', () => {
  let service: SessionStateService;
  let logout: () => Observable<void>;
  let session: () => Observable<SessionState>;
  let answers: (SessionState | null)[];
  let finished: boolean;

  const waits = (ms: number): Promise<unknown> => vi.advanceTimersByTimeAsync(ms);
  const signOut = (): void => {
    service.signOut().subscribe({ next: (answer) => answers.push(answer), complete: () => (finished = true) });
  };

  beforeEach(() => {
    vi.useFakeTimers();
    logout = () => of(undefined);
    session = () => of(state('SignedIn'));
    answers = [];
    finished = false;
    TestBed.configureTestingModule({ providers: [{ provide: DataAuthService, useValue: { signOut: () => logout(), state: () => session() } }] });
    service = TestBed.inject(SessionStateService);
    service.load().subscribe();
  });
  afterEach(() => vi.useRealTimers());

  it.each([
    ['the server ended the session', () => of(undefined)],
    ['ending it failed', () => failure(500)],
  ])('reads the state again when %s', (_name, end) => {
    logout = end;
    session = () => of(state('SignedOut'));
    signOut();

    expect(service.state()?.state).toBe('SignedOut');
    expect([answers.length, finished]).toEqual([1, true]);
  });

  it('reads the state when the sign-out is not answered in time, and leaves the sign-out on its way', async () => {
    const hanging = new Subject<void>();
    logout = () => hanging;
    session = () => of(state('SignedOut'));
    signOut();
    await waits(KC_SIGN_OUT_WAIT_MS - 1);
    expect(finished).toBe(false);
    await waits(1);

    expect(finished).toBe(true);
    expect(service.state()?.state).toBe('SignedOut');
    expect(hanging.observed).toBe(true);
  });

  it('comes to an end when nothing is answered, and no longer counts the person as signed in', async () => {
    logout = () => NEVER;
    session = () => NEVER;
    signOut();
    await waits(2 * KC_SIGN_OUT_WAIT_MS - 1);
    expect(finished).toBe(false);
    await waits(1);

    expect([answers, finished]).toEqual([[null], true]);
    expect(service.state()).toBeNull();
    expect(service.errorKey()).not.toBeNull();
  });

  it('no longer counts the person as signed in when the state cannot be read after the sign-out', () => {
    session = () => failure(503);
    signOut();

    expect([answers, finished]).toEqual([[null], true]);
    expect(service.state()).toBeNull();
  });

  describe('after an end the server has confirmed elsewhere', () => {
    it('counts the person as signed out although the state cannot be read, and keeps the rest of what it knew', () => {
      session = () => of({ ...state('SignedIn'), passwordMinLength: 12 });
      service.load().subscribe();
      const ends = vi.fn();
      TestBed.inject(KcSessionEndService).ended.subscribe(ends);

      service.markSignedOut();
      session = () => failure(500);
      service.load().subscribe();

      expect(service.state()).toMatchObject({ state: 'SignedOut', passwordMinLength: 12 });
      expect(ends).toHaveBeenCalledTimes(1);
    });

    it('does not believe an answer that was asked for before it, but the next one', () => {
      const before = new Subject<SessionState>();
      session = () => before;
      service.load().subscribe();
      service.markSignedOut();
      before.next(state('SignedIn'));
      expect(service.state()?.state).toBe('SignedOut');

      session = () => of(state('SignedIn'));
      service.load().subscribe();
      expect(service.state()?.state).toBe('SignedIn');
    });

    it('still knows nothing when it knew nothing', () => {
      logout = () => NEVER;
      session = () => failure(503);
      service.signOut().subscribe();
      vi.advanceTimersByTime(KC_SIGN_OUT_WAIT_MS);
      service.markSignedOut();

      expect(service.state()).toBeNull();
    });
  });

  it('keeps what it knew when another look at the state fails, and waits for that one as long as it takes', async () => {
    session = () => failure(503);
    service.load().subscribe();
    expect(service.state()?.state).toBe('SignedIn');

    session = () => NEVER;
    let ended = false;
    service.load().subscribe({ complete: () => (ended = true) });
    await waits(60_000);
    expect(ended).toBe(false);
  });
});
