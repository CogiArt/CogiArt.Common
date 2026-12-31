// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { importProvidersFrom } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { TranslateLoader, TranslateModule, TranslateService } from '@ngx-translate/core';
import { firstValueFrom } from 'rxjs';
import { kcTranslateLoader, provideCogiArtCommon, UI_LANGUAGES } from '@cogiart/common/core';
import { THEME_OPTIONS } from '@cogiart/common/theme';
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
  [
    '/api/llm/providers',
    [
      {
        providerId: 'fake',
        providerName: 'Fake',
        baseUrl: 'http://127.0.0.1:5180/fake-llm/v1/',
        requiresApiKey: true,
        hasApiKey: true,
        isEnabled: true,
        apiVersion: null,
        priority: 10,
      },
    ],
  ],
  [
    '/api/llm/models',
    [
      { modelId: 'fake-fake-chat', modelName: 'fake-chat', apiModelId: 'fake-chat', providerId: 'fake', isEnabled: true, isDefault: true },
      { modelId: 'fake-o3-mini', modelName: 'o3-mini', apiModelId: 'o3-mini', providerId: 'fake', isEnabled: true, isDefault: false },
    ],
  ],
  [
    '/api/llm/tasks',
    [
      {
        taskKey: 'writing',
        labelKey: 'demo.task.writing',
        modelId: null,
        effectiveModelId: 'fake-fake-chat',
        effectiveModelName: 'fake-chat',
        fastModelRecommended: false,
        fallbackToDefault: true,
      },
      {
        taskKey: 'speech-correction',
        labelKey: 'ai-settings.task.label.speech-correction',
        modelId: null,
        effectiveModelId: null,
        effectiveModelName: null,
        fastModelRecommended: true,
        fallbackToDefault: false,
      },
    ],
  ],
  ['/api/llm/models/sync-log?limit=20', []],
  ['/api/llm/administration', { providerSettingsLocked: false, allowKeyOverPlainHttp: false }],
  ['/api/llm/usage/today', { counted: true, inputTokens: 0, outputTokens: 0, calls: 0, failedCalls: 0, estimatedCalls: 0 }],
  [
    '/api/mcp/settings',
    { route: '/mcp', serverName: 'cogiart-common-demo', tokenPrefix: 'kcm_', scopes: [], defaultScope: null, tokenLifetimeDays: 90, maxActiveTokensPerOwner: 5 },
  ],
  [
    '/api/mcp/tokens',
    [
      {
        id: '6f1c2b8e-1d2a-4c55-9a7e-0b1f2e3d4c5a',
        label: 'Laptop',
        prefix: 'kcm_ab',
        displaySuffix: 'wxyz',
        scope: null,
        state: 'Active',
        createdUtc: '2026-12-01T10:00:00Z',
        expiresUtc: '2027-03-01T10:00:00Z',
        lastUsedUtc: null,
        revokedUtc: null,
      },
    ],
  ],
  [
    '/api/devices/settings',
    {
      serverOrigin: 'http://127.0.0.1:5180',
      linkScheme: 'kc-demo',
      scopes: ['demo'],
      defaultScope: 'demo',
      pairingCodeLifetimeMinutes: 10,
      maxActiveDevices: 10,
      idleExpiryDays: 90,
    },
  ],
  [
    '/api/devices',
    [
      {
        id: '0d3f1c2b-8e1d-4a2c-955a-7e0b1f2e3d4c',
        name: 'DEMO-PC',
        label: 'Demo client',
        os: 'win',
        arch: 'x86-64',
        scope: 'demo',
        displaySuffix: 'wxyz',
        state: 'Active',
        createdUtc: '2026-12-01T10:00:00Z',
        lastUsedUtc: null,
        revokedUtc: null,
        lastSeenIp: null,
        origin: null,
      },
    ],
  ],
  [
    '/api/devices/events?page=1&pageSize=20',
    [
      {
        id: '5b7e0c1d-2f3a-4b5c-8d9e-0f1a2b3c4d5e',
        occurredUtc: '2026-12-01T10:00:00Z',
        kind: 'Paired',
        deviceId: '0d3f1c2b-8e1d-4a2c-955a-7e0b1f2e3d4c',
        deviceName: 'DEMO-PC',
        address: 'Same',
      },
    ],
  ],
  [
    '/api/mcp-client/settings',
    { allowedHttpsHosts: [], callDeadlineSeconds: 30, maxResponseBytes: 1048576, maxToolCallsPerRun: 10, maxConcurrentCalls: 2, maxConnections: 10 },
  ],
  [
    '/api/mcp-client/connections',
    [
      {
        id: '7a1b2c3d-4e5f-4a6b-8c7d-9e0f1a2b3c4d',
        key: 'peer',
        name: 'Demo peer',
        baseUrl: 'http://127.0.0.1:5182/mcp',
        displaySuffix: '1234',
        tokenSetUtc: '2026-12-01T10:00:00Z',
        tokenExpiresUtc: null,
        tokenRenewedUtc: null,
        tokenRenewalFailedUtc: null,
        madeBySetup: false,
        enabled: true,
        serverName: 'cogiart-common-demo-peer',
        serverVersion: '1.0.0',
        acceptedServerName: 'cogiart-common-demo-peer',
        acceptedServerVersion: '1.0.0',
        serverChanged: false,
        protocolVersion: '2025-11-25',
        scopesSeen: null,
        lastCheckedUtc: '2026-12-01T10:00:00Z',
        lastStatus: 'Ok',
        toolCounts: { accepted: 2, new: 0, changed: 0, gone: 0, unusable: 0 },
      },
    ],
  ],
  [
    '/api/mcp-client/audit?page=1&pageSize=20',
    {
      items: [
        {
          id: 1,
          occurredUtc: '2026-12-01T10:00:00Z',
          kind: 'ConnectionAdded',
          connectionId: '7a1b2c3d-4e5f-4a6b-8c7d-9e0f1a2b3c4d',
          connectionName: 'Demo peer',
          toolName: null,
          runId: null,
          outcome: null,
          policy: null,
          durationMs: 0,
          requestBytes: null,
          responseBytes: null,
          argumentsHmac: null,
          resultHmac: null,
        },
      ],
      total: 1,
    },
  ],
  ['/api/session/second-factor', { totpEnabled: false, totpEnrolledUtc: null, recoveryCodesLeft: 0, canDisable: false, replaceNeedsCurrentCode: false }],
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
        provideCogiArtCommon({ storagePrefix: DEMO_STORAGE_PREFIX, appName: DEMO_APP_NAME, supportedLanguages: UI_LANGUAGES, notifier }),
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
    expect(section?.querySelector('demo-speech-input-bar kc-bar textarea#demo-speech-input')).not.toBeNull();
  });

  it('shows the section "AI" with the library section, its cards and the demo task "writing"', async () => {
    await render('de');

    expect(text('h2#demo-settings-ai-heading')).toBe('KI');
    const section = element().querySelector('section[aria-labelledby="demo-settings-ai-heading"]');
    expect(section?.querySelector('kc-llm-settings-section kc-llm-providers-card')).not.toBeNull();
    expect(section?.querySelector('kc-llm-settings-section kc-llm-models-card')).not.toBeNull();
    expect(section?.querySelector('kc-llm-settings-section kc-llm-sync-log-card')).not.toBeNull();
    const taskCard = section?.querySelector('kc-llm-settings-section kc-llm-task-models-card');
    expect(taskCard?.textContent).toContain('Schreiben');
    expect(taskCard?.textContent).toContain('Standardmodell (fake-chat)');
    expect(taskCard?.textContent).toContain('Keine Korrektur');
    expect(taskCard?.textContent).toContain('Ohne Modell keine Korrektur');
  });

  it('shows the section "Security" with the authenticator card and the sign-in log', async () => {
    await render('en');

    expect(text('#demo-settings-security-heading')).toBe('Security');
    expect(text('#kc-totp-title')).toBe('Authenticator app');
    // The log is read when asked for, by post.
    element().querySelector<HTMLButtonElement>('#kc-sign-in-log-show')!.click();
    const read = TestBed.inject(HttpTestingController).expectOne('/api/session/events');
    expect(read.request.method).toBe('POST');
    read.flush({ items: [], totalCount: 0 });
    await fixture.whenStable();
    fixture.detectChanges();
    expect(text('#kc-sign-in-log-empty')).toBe('No sign-ins yet.');
  });

  it('shows the section "AI tools" with the token card, its tokens and the connection example of the demo API', async () => {
    await render('de');

    expect(text('h2#demo-settings-mcp-heading')).toBe('KI-Werkzeuge');
    const card = element().querySelector('section[aria-labelledby="demo-settings-mcp-heading"] kc-mcp-token-card#demo-mcp-token-card');
    expect(card).not.toBeNull();
    expect(card?.textContent).toContain('Laptop');
    expect(card?.textContent).toContain('kcm_ab…wxyz');
    expect(card?.querySelector('#kc-mcp-snippet-cli code')?.textContent).toContain('cogiart-common-demo');
  });

  it('shows the section "Other apps" with the connections card (the app texts, the peer with its token as last four) and the audit card', async () => {
    await render('en');

    expect(text('h2#demo-settings-mcp-client-heading')).toBe('Other apps');
    const card = element().querySelector('#demo-settings-mcp-client-row kc-mcp-client-connections-card#demo-mcp-client-connections-card');
    expect(card?.textContent).toContain("The demo's assistant may then use the tools you allow.");
    expect(card?.textContent).toContain('A real app passes it on to its language model');
    expect(card?.textContent).toContain('Demo peer');
    expect(card?.textContent).toContain('1234');
    const audit = element().querySelector('#demo-settings-mcp-client-row kc-mcp-client-audit-card#demo-mcp-client-audit-card');
    expect(audit?.textContent).toContain('Demo peer');
  });

  it('shows the section "Devices" with the device card, the paired demo client and its events', async () => {
    await render('en');

    expect(text('h2#demo-settings-devices-heading')).toBe('Devices');
    const card = element().querySelector('section[aria-labelledby="demo-settings-devices-heading"] kc-device-card#demo-device-card');
    expect(card).not.toBeNull();
    expect(card?.textContent).toContain('Demo client');
    expect(card?.textContent).toContain('Connect DemoClient');
    const events = element().querySelector('#demo-settings-devices-row kc-device-events-card#demo-device-events-card');
    expect(events?.textContent).toContain('Device paired');
    expect(events?.textContent).toContain('DEMO-PC');
    expect(events?.textContent).toContain("Same address as the device's last one");
  });

  it('offers all eight themes and the four languages of the demo', async () => {
    await render('en');

    expect(element().querySelectorAll('#kc-appearance-theme-select option')).toHaveLength(THEME_OPTIONS.length);
    const languages = [...element().querySelectorAll<HTMLOptionElement>('#kc-appearance-language-select option')].map((option) => option.value);
    expect(languages).toEqual([...UI_LANGUAGES]);
  });

  it.each(UI_LANGUAGES.map((language) => [language]))('shows no raw key in %s', async (language) => {
    await render(language);

    expect(element().textContent).not.toMatch(/\b(?:demo|profile|theme|settings|speech|common|assistant|auth)\.[a-z-]+\.[a-z-]+/);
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