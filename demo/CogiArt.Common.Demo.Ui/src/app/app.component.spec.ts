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

  it('shows the frame page from the address without loading a session', () => {
    const load = vi.fn(() => of(null));
    const address = globalThis.location.href;
    globalThis.history.replaceState(null, '', '/?page=frame');
    TestBed.configureTestingModule({
      providers: [
        { provide: SessionStateService, useValue: { state: signal(null), load, signOut: () => of(null) } },
        { provide: PreferenceSyncService, useValue: { load: vi.fn() } },
      ],
    });
    TestBed.overrideComponent(AppComponent, { set: { template: '@if (frame.active) { <p id="frame-branch"></p> }', imports: [] } });

    const fixture = TestBed.createComponent(AppComponent);
    fixture.detectChanges();
    globalThis.history.replaceState(null, '', address);

    expect((fixture.nativeElement as HTMLElement).querySelector('#frame-branch')).not.toBeNull();
    expect(load).not.toHaveBeenCalled();
  });
});
