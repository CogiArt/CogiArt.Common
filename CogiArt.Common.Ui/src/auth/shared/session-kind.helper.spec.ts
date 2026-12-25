// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { KcSessionKind, kcSessionKind, KcSessionRestrictionService } from '../../core';
import { kcTestConfig } from '../../testing/kc-test-config.testing';
import { kcSessionKindOf } from './session-kind.helper';
import { SessionStateService } from './session-state.service';

describe('kcSessionKindOf', () => {
  afterEach(() => TestBed.resetTestingModule());

  it.each<[Parameters<typeof kcSessionKindOf>[0], KcSessionKind]>([
    [null, 'Own'],
    [{ signedInVia: 'Password' }, 'Own'],
    [{ signedInVia: 'Source', signInAtHouse: false }, 'Own'],
    [{ signedInVia: 'Source', signInAtHouse: true }, 'House'],
    [{ signInAtHouse: true }, 'House'],
    [{ signedInVia: 'EmergencyLink', signInAtHouse: true }, 'EmergencyLink'],
  ])('reads %o as %s', (state, kind) => {
    expect(kcSessionKindOf(state)).toBe(kind);
  });

  it('is taken over with every session state', () => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(), kcTestConfig()] });
    TestBed.inject(SessionStateService).load().subscribe();

    TestBed.inject(HttpTestingController)
      .expectOne('/api/session')
      .flush({ state: 'SignedIn', signedInVia: 'EmergencyLink', signInAtHouse: true, recoveryRestricted: true });

    expect(kcSessionKind()).toBe('EmergencyLink');
    expect(TestBed.inject(KcSessionRestrictionService).restricted()).toBe(true);
  });
});
