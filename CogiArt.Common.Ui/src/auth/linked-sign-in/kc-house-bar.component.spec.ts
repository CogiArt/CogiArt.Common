// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { DOCUMENT } from '@angular/common';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { documentWithShell, FakeShell, fakeShell } from '../../testing/fake-shell.testing';
import { kcTestConfig } from '../../testing/kc-test-config.testing';
import { KcHouseBarComponent } from './kc-house-bar.component';

describe('KcHouseBarComponent', () => {
  let shell: FakeShell;
  let fixture: ComponentFixture<KcHouseBarComponent>;

  const setup = async (signedIn: boolean | null): Promise<void> => {
    shell = fakeShell(2, true, undefined, undefined, true, true);
    TestBed.configureTestingModule({
      imports: [KcHouseBarComponent],
      providers: [kcTestConfig(), provideHttpClient(), provideHttpClientTesting(), provideRouter([{ path: '**', children: [] }]), { provide: DOCUMENT, useValue: documentWithShell(shell) }],
    });
    fixture = TestBed.createComponent(KcHouseBarComponent);
    fixture.componentRef.setInput('signedOutPath', '/sign-in');
    fixture.componentRef.setInput('signedIn', signedIn);
    fixture.detectChanges();
    await vi.advanceTimersByTimeAsync(500);
  };

  beforeEach(() => vi.useFakeTimers());
  afterEach(() => vi.useRealTimers());

  it('waits while the session is not known', async () => {
    await setup(null);

    expect(shell.navigations).toEqual([]);
  });

  it('with a session says that it is ready and listens', async () => {
    await setup(true);
    fixture.componentRef.setInput('signedIn', true);
    fixture.detectChanges();

    expect(shell.navigations).toEqual(['/bar/__ready?contract=1', '/__shell/listen?contract=2']);
  });

  it('without a session leaves its route and says nothing', async () => {
    await setup(false);

    expect(TestBed.inject(Router).url).toBe('/sign-in');
    expect(shell.navigations).toEqual([]);
  });
});
