// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { importProvidersFrom } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { TranslateLoader, TranslateModule, TranslateService } from '@ngx-translate/core';
import { firstValueFrom } from 'rxjs';
import { kcTranslateLoader, provideKlacksCommon, UI_LANGUAGES } from '@klacks/common/core';
import { THEME_OPTIONS } from '@klacks/common/theme';
import { DEMO_APP_NAME, DEMO_STORAGE_PREFIX } from '../demo.constants';
import { DemoNotifier } from '../demo-notifier';
import { DemoTranslateLoader } from '../demo-translate-loader';
import { SettingsPageComponent } from './settings-page.component';

const SPEECH_ANSWERS: readonly (readonly [string, object])[] = [
  [
    '/api/speech/settings',
    {
      engine: 'LocalStt',
      spokenReplies: true,
      replyVoice: 'supertonic:F1',
      aiCorrection: true,
      cleanup: false,
      cleanupService: 'Ready',
      cleanupOftenSlow: false,
      recognitionModel: 'parakeet-tdt-0.6b-v3-int8',
      usableCloudModels: [],
    },
  ],
  ['/api/speech/status', { engine: 'LocalStt', ready: true, reason: null, chosenModel: 'Ready' }],
  ['/api/speech/glossary', { builtIn: [{ term: 'Mirabelle', mishearings: ['mira bell'] }], own: [] }],
  ['/api/speech/voice', { ready: true, reason: null, spokenReplies: true, replyVoice: 'supertonic:F1', models: 'Ready' }],
];

describe('SettingsPageComponent', () => {
  let fixture: ComponentFixture<SettingsPageComponent>;
  let notifier: DemoNotifier;

  const element = (): HTMLElement => fixture.nativeElement as HTMLElement;
  const text = (selector: string): string => element().querySelector(selector)?.textContent?.trim() ?? '';

  const answerSpeech = async (): Promise<void> => {
    const backend = TestBed.inject(HttpTestingController);
    for (let round = 0; round < 3; round++) {
      for (const [url, body] of SPEECH_ANSWERS) {
        for (const request of backend.match(url)) if (!request.cancelled) request.flush(body);
      }
      await fixture.whenStable();
      fixture.detectChanges();
    }
  };

  const render = async (language: string): Promise<void> => {
    await firstValueFrom(TestBed.inject(TranslateService).use(language));
    fixture = TestBed.createComponent(SettingsPageComponent);
    fixture.detectChanges();
    await answerSpeech();
  };

  beforeEach(() => {
    localStorage.clear();
    notifier = new DemoNotifier();
    TestBed.configureTestingModule({
      imports: [SettingsPageComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideKlacksCommon({ storagePrefix: DEMO_STORAGE_PREFIX, appName: DEMO_APP_NAME, supportedLanguages: UI_LANGUAGES, notifier }),
        { provide: DemoNotifier, useValue: notifier },
        importProvidersFrom(
          TranslateModule.forRoot({ loader: { provide: TranslateLoader, useFactory: () => kcTranslateLoader(new DemoTranslateLoader()) } }),
        ),
      ],
    });
  });

  afterEach(() => {
    TestBed.inject(HttpTestingController).verify();
  });

  it('shows the headline, the section header and the appearance card with the texts of library and demo merged', async () => {
    await render('de');

    expect(text('#demo-settings-headline')).toBe('Einstellungen');
    expect(text('h2#demo-settings-appearance-heading')).toBe('Darstellung');
    expect(element().querySelector('section kc-appearance-card#demo-appearance-card')).not.toBeNull();
    expect(text('#kc-appearance-language-hint')).toBe('Die Sprache gilt für alle Texte dieser Demo.');
    expect(text('#kc-appearance-header')).not.toBe('profile.settings.title');
  });

  it('shows the section "Speech" with the four library cards and the demo input bar', async () => {
    await render('de');

    expect(text('h2#demo-settings-speech-heading')).toBe('Sprache');
    const section = element().querySelector('section[aria-labelledby="demo-settings-speech-heading"]');
    expect(section?.querySelector('kc-speech-settings-card')).not.toBeNull();
    expect(section?.querySelector('kc-speech-glossary-card')).not.toBeNull();
    expect(section?.querySelector('kc-speech-microphone-test-card')).not.toBeNull();
    expect(section?.querySelector('kc-speech-voice-card#demo-speech-voice-card')).not.toBeNull();
    expect(section?.querySelector('demo-speech-input-bar button#demo-voice-answer')).not.toBeNull();
    expect(section?.querySelector('demo-speech-input-bar input#demo-speech-input')).not.toBeNull();
    expect(text('#demo-speech-phase')).toBe('Bereit');
  });

  it('offers all eight themes and the four languages of the demo', async () => {
    await render('en');

    expect(element().querySelectorAll('#kc-appearance-theme-select option')).toHaveLength(THEME_OPTIONS.length);
    const languages = [...element().querySelectorAll<HTMLOptionElement>('#kc-appearance-language-select option')].map((option) => option.value);
    expect(languages).toEqual([...UI_LANGUAGES]);
  });

  it.each(UI_LANGUAGES.map((language) => [language]))('shows no raw key in %s', async (language) => {
    await render(language);

    expect(element().textContent).not.toMatch(/\b(?:demo|profile|theme|settings|speech|common|assistant)\.[a-z-]+\.[a-z-]+/);
  });

  it('shows the error text the library reports and none before', async () => {
    await render('en');
    expect(element().querySelector('#demo-settings-error')).toBeNull();

    notifier.error('profile.settings.preferences-save-error');
    fixture.detectChanges();

    expect(element().querySelector('#demo-settings-error')?.getAttribute('role')).toBe('alert');
    expect(text('#demo-settings-error')).toContain(DEMO_APP_NAME);
  });
});