// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Composition root of the demo: HTTP client with the demo request header and the session interceptor (a 401 loads the session state again), translations (library texts merged with the demo's
 * own), the library configuration with all four languages, the public address of the API for the MCP connection examples, the demo notifier (passed as a class; the library
 * wires its failures to it), the demo's microphone permission reset and its speech settings opener (scrolls to the card), and the start of theme, language and the server
 * preferences. The first page waits until the language file is loaded.
 */
import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { ApplicationConfig, importProvidersFrom, inject, provideAppInitializer } from '@angular/core';
import { provideRouter } from '@angular/router';
import { TranslateLoader, TranslateModule } from '@ngx-translate/core';
import { tap } from 'rxjs';
import { kcOwnProofInterceptor } from '@cogiart/common/auth';
import { kcTranslateLoader, provideCogiArtCommon, UI_LANGUAGES } from '@cogiart/common/core';
import { PreferenceSyncService } from '@cogiart/common/appearance';
import { LanguageService } from '@cogiart/common/language';
import { KcHouseReturnComponent } from '@cogiart/common/house-return';
import { KC_HOUSE_CLOCK } from '@cogiart/common/house-way';
import { KC_MCP_PUBLIC_BASE_URL } from '@cogiart/common/mcp';
import { ThemeService } from '@cogiart/common/theme';
import { DEMO_API_PUBLIC_URL, DEMO_APP_NAME, DEMO_STORAGE_PREFIX } from './demo.constants';
import { demoMicPermissionReset } from './demo-mic-permission-reset';
import { demoOpenSpeechSettings } from './demo-open-speech-settings';
import { DemoNotifier } from './demo-notifier';
import { demoRequestInterceptor } from './demo-request.interceptor';
import { demoSessionInterceptor } from './demo-session.interceptor';
import { demoHouseClock } from './house-page/demo-house-clock';
import { DemoHousePageComponent } from './house-page/demo-house-page.component';
import { DemoSensitivePageComponent } from './sensitive-page/demo-sensitive-page.component';
import { DemoTranslateLoader } from './demo-translate-loader';

export const appConfig: ApplicationConfig = {
  providers: [
    provideRouter([
      { path: 'from-house', component: KcHouseReturnComponent },
      { path: 'allow', component: DemoHousePageComponent },
      { path: 'sensitive', component: DemoSensitivePageComponent },
      { path: '**', children: [] },
    ]),
    provideHttpClient(withInterceptors([demoRequestInterceptor, demoSessionInterceptor, kcOwnProofInterceptor])),
    provideCogiArtCommon({
      storagePrefix: DEMO_STORAGE_PREFIX,
      appName: DEMO_APP_NAME,
      supportedLanguages: UI_LANGUAGES,
      notifier: DemoNotifier,
      micPermissionReset: demoMicPermissionReset,
      openSpeechSettings: demoOpenSpeechSettings,
    }),
    { provide: KC_HOUSE_CLOCK, useValue: demoHouseClock },
    { provide: KC_MCP_PUBLIC_BASE_URL, useValue: DEMO_API_PUBLIC_URL },
    importProvidersFrom(
      TranslateModule.forRoot({
        loader: { provide: TranslateLoader, useFactory: () => kcTranslateLoader(new DemoTranslateLoader()) },
      }),
    ),
    provideAppInitializer(() => {
      const preferences = inject(PreferenceSyncService);
      inject(ThemeService).start();
      return inject(LanguageService)
        .start()
        .pipe(tap(() => preferences.load()));
    }),
  ],
};