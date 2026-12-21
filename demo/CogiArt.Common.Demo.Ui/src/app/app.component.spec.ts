// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { of } from 'rxjs';
import { PreferenceSyncService } from '@cogiart/common/appearance';
import { SessionStateService } from '@cogiart/common/auth';
import { AppComponent } from './app.component';

describe('AppComponent', () => {
  it('loads the server preferences again each time the owner is signed in', () => {
    const state = signal<{ state: string } | null>(null);
    const load = vi.fn();
    TestBed.configureTestingModule({
      providers: [
        { provide: SessionStateService, useValue: { state, load: () => of(null), signOut: () => of(null) } },
        { provide: PreferenceSyncService, useValue: { load } },
      ],
    });
    TestBed.overrideComponent(AppComponent, { set: { template: '', imports: [] } });
    const fixture = TestBed.createComponent(AppComponent);
    fixture.detectChanges();
    expect(load).not.toHaveBeenCalled();

    state.set({ state: 'SignedOut' });
    TestBed.tick();
    expect(load).not.toHaveBeenCalled();

    state.set({ state: 'SignedIn' });
    TestBed.tick();
    expect(load).toHaveBeenCalledTimes(1);
  });
});
