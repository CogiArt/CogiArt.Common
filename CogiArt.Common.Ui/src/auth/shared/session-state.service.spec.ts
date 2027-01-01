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

  describe('when the state cannot be read after the sign-out', () => {
    beforeEach(() => (session = () => failure(503)));

    it.each([
      ['the server confirmed it', () => of(undefined)],
      ['there was no session any more', () => failure(401)],
    ])('counts the person as signed out once %s', (_name, end) => {
      const ends = vi.fn();
      TestBed.inject(KcSessionEndService).ended.subscribe(ends);
      logout = end;
      signOut();

      expect([answers.map((answer) => answer?.state), finished]).toEqual([['SignedOut'], true]);
      expect(service.state()?.state).toBe('SignedOut');
      expect(ends).toHaveBeenCalledTimes(1);
    });

    it.each([500, 503, 0])('claims nothing when the sign-out itself failed with %s', (status) => {
      logout = () => failure(status);
      signOut();

      expect([answers, finished]).toEqual([[null], true]);
      expect(service.state()).toBeNull();
    });

    it('claims nothing when the sign-out was not answered', async () => {
      logout = () => NEVER;
      signOut();
      await waits(KC_SIGN_OUT_WAIT_MS);

      expect([answers, finished]).toEqual([[null], true]);
      expect(service.state()).toBeNull();
    });

    it('believes the confirmation of a second try after an unclear first one', () => {
      logout = () => failure(503);
      signOut();
      logout = () => of(undefined);
      signOut();

      expect(answers.map((answer) => answer?.state)).toEqual([undefined, 'SignedOut']);
    });
  });

  it.each(['SignedIn', 'SetupRequired'])('lets the server decide when it says %s after a confirmed sign-out', (name) => {
    session = () => of(state(name));
    signOut();

    expect(service.state()?.state).toBe(name);
  });

  describe('when something newer is known by the time the state turns out to be unreadable', () => {
    it('keeps a new sign-in that was read after the confirmation', async () => {
      session = () => NEVER;
      signOut();
      session = () => of(state('SignedIn'));
      service.load().subscribe();
      await waits(KC_SIGN_OUT_WAIT_MS);

      expect(service.state()?.state).toBe('SignedIn');
      expect(answers).toEqual([state('SignedIn')]);
    });

    it('does not take an answer for a new sign-in that was asked for before the confirmation', async () => {
      const ending = new Subject<void>();
      const older = new Subject<SessionState>();
      logout = () => ending;
      signOut();
      session = () => older;
      service.load().subscribe();
      session = () => NEVER;
      ending.next();
      ending.complete();
      older.next(state('SignedIn'));
      await waits(KC_SIGN_OUT_WAIT_MS);

      expect(service.state()?.state).toBe('SignedOut');
      expect(answers).toEqual([state('SignedOut')]);
    });

    it('stays signed out when a second click is not answered after a confirmed first one', async () => {
      session = () => failure(500);
      signOut();
      expect(service.state()?.state).toBe('SignedOut');
      logout = () => NEVER;
      signOut();
      await waits(KC_SIGN_OUT_WAIT_MS);

      expect(service.state()?.state).toBe('SignedOut');
      expect(answers).toEqual([state('SignedOut'), state('SignedOut')]);
    });

    it('keeps an answer that was asked for after a click that is never answered', async () => {
      logout = () => NEVER;
      signOut();
      service.load().subscribe();
      session = () => failure(500);
      await waits(KC_SIGN_OUT_WAIT_MS);

      expect(service.state()?.state).toBe('SignedIn');
    });
  });

  describe('a confirmation that comes after the wait', () => {
    let late: Subject<void>;
    let read: Subject<SessionState>;
    const confirm = (): void => {
      late.next();
      late.complete();
    };

    beforeEach(async () => {
      late = new Subject();
      read = new Subject();
      logout = () => late;
      session = () => read;
      signOut();
      await waits(KC_SIGN_OUT_WAIT_MS);
    });

    it('still counts while the state is being read', () => {
      confirm();
      read.error(new HttpErrorResponse({ status: 503 }));

      expect(answers.map((answer) => answer?.state)).toEqual(['SignedOut']);
    });

    it('changes nothing once the sign-out was reported as unclear, so it cannot end a new sign-in', () => {
      read.error(new HttpErrorResponse({ status: 503 }));
      expect(answers).toEqual([null]);
      session = () => of(state('SignedIn'));
      service.load().subscribe();

      confirm();

      expect(service.state()?.state).toBe('SignedIn');
    });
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

  describe('answers that arrive in another order than they were asked for', () => {
    const asks = (): { answer: Subject<SessionState>; got: (SessionState | null)[] } => {
      const answer = new Subject<SessionState>();
      const got: (SessionState | null)[] = [];
      session = () => answer;
      service.load().subscribe((value) => got.push(value));
      return { answer, got };
    };

    it('does not sign the person in again by an answer that is older than the sign-out, and gives its caller what is known now', () => {
      const old = asks();
      session = () => of(state('SignedOut'));
      signOut();
      old.answer.next(state('SignedIn'));

      expect(service.state()?.state).toBe('SignedOut');
      expect(old.got).toEqual([state('SignedOut')]);
    });

    it('keeps a newer sign-in when the answer to the sign-out comes after it, and says so to the caller', () => {
      const late = new Subject<SessionState>();
      session = () => late;
      signOut();
      session = () => of(state('SignedIn'));
      service.load().subscribe();
      late.next(state('SignedOut'));
      late.complete();

      expect(service.state()?.state).toBe('SignedIn');
      expect(answers).toEqual([state('SignedIn')]);
    });

    it('takes a sign-in that was asked for after the sign-out although the question of the sign-out got no answer', async () => {
      session = () => NEVER;
      signOut();
      const newer = asks();
      await waits(KC_SIGN_OUT_WAIT_MS);
      expect(service.state()?.state).toBe('SignedOut');

      newer.answer.next(state('SignedIn'));
      expect(service.state()?.state).toBe('SignedIn');
      expect(newer.got).toEqual([state('SignedIn')]);
    });

    it('does not believe an answer from before a confirmed end when no other question was answered', async () => {
      const old = asks();
      session = () => NEVER;
      signOut();
      await waits(KC_SIGN_OUT_WAIT_MS);
      old.answer.next(state('SignedIn'));

      expect(service.state()?.state).toBe('SignedOut');
      expect(old.got).toEqual([state('SignedOut')]);
    });

    it('lets a question that fails after a newer answer leave no error, and gives its caller what is known now', () => {
      const old = asks();
      session = () => of(state('SignedIn'));
      service.load().subscribe();
      old.answer.error(new HttpErrorResponse({ status: 503 }));

      expect(service.errorKey()).toBeNull();
      expect(old.got).toEqual([state('SignedIn')]);
    });

    it.each(['SignedOut', 'SetupRequired'])('takes %s also from a question that was asked before an end', (name) => {
      logout = () => NEVER;
      session = () => NEVER;
      signOut();
      vi.advanceTimersByTime(2 * KC_SIGN_OUT_WAIT_MS);
      expect(service.state()).toBeNull();
      const old = asks();
      service.markSignedOut();
      old.answer.next(state(name));

      expect(service.state()?.state).toBe(name);
      expect(old.got).toEqual([state(name)]);
    });

    it('takes a new sign-in that is being read when an unclear sign-out is confirmed after all', async () => {
      const confirmation = new Subject<void>();
      logout = () => confirmation;
      session = () => failure(503);
      signOut();
      await waits(KC_SIGN_OUT_WAIT_MS);
      expect(service.state()).toBeNull();
      const newer = asks();
      confirmation.complete();
      newer.answer.next(state('SignedIn'));

      expect(service.state()?.state).toBe('SignedIn');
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
