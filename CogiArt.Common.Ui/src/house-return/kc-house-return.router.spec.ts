// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/** Address and router state are without the fragment, also after the next navigation. Run with the real router and location. */
import { BrowserPlatformLocation, PlatformLocation } from '@angular/common';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { NavigationEnd, provideRouter, Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { filter, firstValueFrom } from 'rxjs';
import { kcTestConfig } from '../testing/kc-test-config.testing';
import { kcTestTranslation } from '../testing/kc-translation.testing';
import { KcHouseReturnComponent } from './kc-house-return.component';

describe('KcHouseReturnComponent and the router', () => {
  const settle = (): Promise<unknown> => new Promise((resolve) => setTimeout(resolve, 20));
  const address = (): string => window.location.pathname + window.location.hash;
  // The router takes a changed hash over several timers, so the end of the navigation without the fragment is awaited, not a time.
  // Ask for it before the step that brings the fragment.
  const released = (router: Router): Promise<unknown> =>
    firstValueFrom(router.events.pipe(filter((event) => event instanceof NavigationEnd && event.urlAfterRedirects === '/from-house')));

  afterEach(() => window.history.replaceState(null, '', '/'));

  const configure = (): void => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([
          { path: 'from-house', component: KcHouseReturnComponent },
          { path: 'closed', component: KcHouseReturnComponent, canActivate: [() => false] },
        ]),
        { provide: PlatformLocation, useClass: BrowserPlatformLocation },
        kcTestConfig({}),
        kcTestTranslation(),
      ],
    });
  };

  it('leaves nothing of a fragment that arrives on the open page by a change of the hash', async () => {
    configure();
    const harness = await RouterTestingHarness.create();
    const router = TestBed.inject(Router);
    router.initialNavigation();
    await harness.navigateByUrl('/from-house');
    await settle();

    const gone = released(router);
    window.location.hash = `kc1=${'b'.repeat(32)}.${'R'.repeat(43)}`;
    await gone;

    expect([router.url, address()]).toEqual(['/from-house', '/from-house']);
  });

  it('leaves nothing of the release in the router or the address, also after a cancelled navigation', async () => {
    configure();
    const harness = await RouterTestingHarness.create();
    const router = TestBed.inject(Router);
    const gone = released(router);
    await harness.navigateByUrl(`/from-house#kc1=${'b'.repeat(32)}.${'R'.repeat(43)}`);
    await gone;
    expect([router.url, address()]).toEqual(['/from-house', '/from-house']);

    await router.navigateByUrl('/closed');
    await settle();

    expect([router.url, address()]).toEqual(['/from-house', '/from-house']);
  });
});
