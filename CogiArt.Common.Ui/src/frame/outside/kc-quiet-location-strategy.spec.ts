// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { Location, LocationStrategy } from '@angular/common';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { KcQuietLocationStrategy } from './kc-quiet-location-strategy';

describe('KcQuietLocationStrategy', () => {
  it('moves the router and leaves the address of the browser alone', async () => {
    TestBed.configureTestingModule({
      providers: [provideRouter([{ path: '**', children: [] }]), { provide: LocationStrategy, useClass: KcQuietLocationStrategy }],
    });
    const before = window.location.href;
    const router = TestBed.inject(Router);

    await router.navigateByUrl('/profile?x=1');

    expect([router.url, TestBed.inject(Location).path(), window.location.href]).toEqual(['/profile?x=1', '/profile?x=1', before]);
  });
});
