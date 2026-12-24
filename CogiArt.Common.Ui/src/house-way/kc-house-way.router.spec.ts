// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/** The fragment also leaves the router's state, so the router never writes it back. Run with the real router and browser location. */
import { BrowserPlatformLocation, PlatformLocation } from '@angular/common';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { Component, inject } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { kcTestConfig } from '../testing/kc-test-config.testing';
import { KcHouseWayService } from './kc-house-way.service';

const REQUEST = `cogiart-signin1.${'a'.repeat(32)}.${'b'.repeat(32)}.${'c'.repeat(64)}.open`;

@Component({ template: '' })
class HousePageComponent {
  readonly taken = inject(KcHouseWayService).takeFromAddress();
}

describe('KcHouseWayService and the router', () => {
  const settle = (): Promise<unknown> => new Promise((resolve) => setTimeout(resolve, 20));
  const open = async (): Promise<Router> => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([
          { path: 'allow', component: HousePageComponent },
          { path: 'closed', component: HousePageComponent, canActivate: [() => false] },
        ]),
        { provide: PlatformLocation, useClass: BrowserPlatformLocation },
        kcTestConfig({}),
      ],
    });
    const harness = await RouterTestingHarness.create();
    TestBed.inject(Router).setUpLocationChangeListener();
    await harness.navigateByUrl(`/allow#${REQUEST}`);
    await settle();
    return TestBed.inject(Router);
  };
  const address = (): string => window.location.pathname + window.location.hash;

  afterEach(() => window.history.replaceState(null, '', '/'));

  it('takes the request while the page is created and leaves nothing of it in the router or the address', async () => {
    const router = await open();

    expect(TestBed.inject(KcHouseWayService).shown()?.ask.request).toBe(REQUEST);
    expect(router.url).toBe('/allow');
    expect(address()).toBe('/allow');
  });

  it('stays on the page when it is taken before the router has begun its first navigation', async () => {
    window.history.replaceState(null, '', `/allow#${REQUEST}`);
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([{ path: 'allow', component: HousePageComponent }]),
        { provide: PlatformLocation, useClass: BrowserPlatformLocation },
        kcTestConfig({}),
      ],
    });
    TestBed.createComponent(HousePageComponent);
    const router = TestBed.inject(Router);

    router.initialNavigation();
    await settle();

    expect([router.url, address()]).toEqual(['/allow', '/allow']);
  });

  it('brings nothing back after a cancelled navigation', async () => {
    const router = await open();

    await router.navigateByUrl('/closed');
    await settle();

    expect(router.url).toBe('/allow');
    expect(address()).toBe('/allow');
  });

  it('brings nothing back after a change of the fragment', async () => {
    const router = await open();

    window.history.pushState(null, '', '/allow#other');
    window.dispatchEvent(new PopStateEvent('popstate'));
    await settle();
    TestBed.inject(KcHouseWayService).takeFromAddress();
    await settle();

    expect(router.url).toBe('/allow');
    expect(address()).toBe('/allow');
    expect(TestBed.inject(KcHouseWayService).shown()?.ask.request).toBe(REQUEST);
  });
});
