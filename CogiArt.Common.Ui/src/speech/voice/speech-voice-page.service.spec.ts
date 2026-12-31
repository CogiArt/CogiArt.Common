// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { firstValueFrom, Subject } from 'rxjs';
import { SpeechUseService } from '../shared/speech-use.service';
import { KC_WAIT } from '../../core';
import { SpeechOutputController } from '../output/speech-output.controller';
import { SpeechSettingsRevisionService } from '../settings/speech-settings-revision.service';
import { SpeechSaveErrorKeys } from '../shared/speech-error-keys.constants';
import { VoiceStatus } from '../shared/voice-status.interface';
import { kcTestConfig } from '../../testing/kc-test-config.testing';
import { SpeechVoicePageService } from './speech-voice-page.service';

const SETTINGS = '/api/speech/settings';
const STORED = { engine: 'LocalStt', spokenReplies: true, replyVoice: 'supertonic:F1' };
const NO_CONTENT = { status: 204, statusText: 'No Content' };

describe('SpeechVoicePageService', () => {
  let page: SpeechVoicePageService;
  let http: HttpTestingController;
  let speech: {
    refresh: ReturnType<typeof vi.fn>;
    refreshQuietly: ReturnType<typeof vi.fn>;
    sample: ReturnType<typeof vi.fn>;
    stop: ReturnType<typeof vi.fn>;
    status: ReturnType<typeof signal<VoiceStatus | null>>;
    refreshing: ReturnType<typeof signal<boolean>>;
    speaking: ReturnType<typeof signal<boolean>>;
    failureKey: ReturnType<typeof signal<string | null>>;
  };
  let revision: SpeechSettingsRevisionService;
  let wait: Subject<void>;

  beforeEach(() => {
    wait = new Subject<void>();
    speech = {
      refresh: vi.fn(),
      refreshQuietly: vi.fn(),
      sample: vi.fn(),
      stop: vi.fn(),
      status: signal<VoiceStatus | null>(null),
      refreshing: signal(false),
      speaking: signal(false),
      failureKey: signal<string | null>(null),
    };
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        kcTestConfig(),
        SpeechVoicePageService,
        { provide: SpeechOutputController, useValue: speech },
        { provide: KC_WAIT, useValue: () => wait },
      ],
    });
    page = TestBed.inject(SpeechVoicePageService);
    revision = TestBed.inject(SpeechSettingsRevisionService);
    http = TestBed.inject(HttpTestingController);
    TestBed.tick();
  });

  afterEach(() => {
    http.verify();
    TestBed.resetTestingModule();
  });

  it('loads the settings and the voice state when it opens', () => {
    http.expectOne(SETTINGS).flush(STORED);

    expect(page.settings()).toEqual(STORED);
    expect(speech.refresh).toHaveBeenCalledTimes(1);
  });

  it.each([
    [true, true],
    [false, false],
  ])('counts switching spoken replies to %s on the card as working with speech: %s', async (spokenReplies, used) => {
    http.expectOne(SETTINGS).flush(STORED);

    const saved = firstValueFrom(page.saveVoice({ spokenReplies }));
    http.expectOne({ method: 'PUT' }).flush(null, NO_CONTENT);
    await saved;
    TestBed.tick();

    expect(TestBed.inject(SpeechUseService).used).toBe(used);
    http.match(SETTINGS).forEach((request) => request.flush(STORED));
  });

  it('reads everything again when the recognition card saved', () => {
    http.expectOne(SETTINGS).flush(STORED);

    revision.changed();
    TestBed.tick();

    http.expectOne(SETTINGS).flush(STORED);
    expect(speech.refresh).toHaveBeenCalledTimes(2);
  });

  it('asks for the voice state again quietly while the speech models are being installed, until they are there', () => {
    http.expectOne(SETTINGS).flush(STORED);
    const installing: VoiceStatus = {
      ready: false,
      reason: 'ModelsInstalling',
      spokenReplies: true,
      replyVoice: 'supertonic:F1',
      models: 'Installing',
    };

    speech.status.set(installing);
    TestBed.tick();
    wait.next();
    expect(speech.refreshQuietly).toHaveBeenCalledTimes(1);
    speech.status.set({ ...installing, reason: 'ModelsInstallRetrying', models: 'FailedWillRetry' });
    TestBed.tick();
    wait.next();
    expect(speech.refreshQuietly).toHaveBeenCalledTimes(2);

    speech.status.set({ ...installing, ready: true, reason: null, models: 'Ready' });
    TestBed.tick();

    expect(wait.observed).toBe(false);
    expect(speech.refresh).toHaveBeenCalledTimes(1);
  });

  it('does not ask again for a voice that is missing for another reason', () => {
    http.expectOne(SETTINGS).flush(STORED);

    speech.status.set({ ready: false, reason: 'VoiceNotInstalled', spokenReplies: true, replyVoice: 'supertonic:F1', models: 'Ready' });
    TestBed.tick();

    expect(wait.observed).toBe(false);
  });

  describe('saveVoice', () => {
    beforeEach(() => http.expectOne(SETTINGS).flush(STORED));

    it('repeats the engine, sends only the changed field, tells the speech cards and reloads', async () => {
      const result = firstValueFrom(page.saveVoice({ spokenReplies: false }));

      const put = http.expectOne('/api/speech/voice/spoken-replies');
      expect(put.request.method).toBe('PUT');
      expect(put.request.body).toEqual({ spokenReplies: false });
      put.flush(null, NO_CONTENT);

      expect(await result).toEqual({ errorKey: null, sessionEnded: false });
      expect(revision.revision()).toBe(1);
      TestBed.tick();
      http.expectOne(SETTINGS).flush({ ...STORED, spokenReplies: false });
      expect(speech.refresh).toHaveBeenCalledTimes(2);
      expect(page.settings()?.spokenReplies).toBe(false);
    });

    it('sends the chosen voice', async () => {
      const result = firstValueFrom(page.saveVoice({ replyVoice: 'supertonic:M3' }));

      http.expectOne({ method: 'GET', url: SETTINGS }).flush(STORED);
      const put = http.expectOne(SETTINGS);
      expect(put.request.body).toEqual({ engine: 'LocalStt', replyVoice: 'supertonic:M3' });
      put.flush(null, NO_CONTENT);
      await result;
      TestBed.tick();
      http.expectOne(SETTINGS).flush(STORED);
    });

    it('keeps speech off that was switched off elsewhere when only the voice is changed', () => {
      page.saveVoice({ replyVoice: 'supertonic:M3' }).subscribe();

      http.expectOne({ method: 'GET', url: SETTINGS }).flush({ ...STORED, engine: 'None' });

      expect(http.expectOne({ method: 'PUT', url: SETTINGS }).request.body).toEqual({ engine: 'None', replyVoice: 'supertonic:M3' });
    });

    it('saves nothing and names the failure when the engine cannot be read', async () => {
      const result = firstValueFrom(page.saveVoice({ replyVoice: 'supertonic:M3' }));

      http.expectOne({ method: 'GET', url: SETTINGS }).flush(null, { status: 500, statusText: 'x' });

      expect(await result).toEqual({ errorKey: 'errors.generic', sessionEnded: false });
      http.expectNone({ method: 'PUT' });
    });

    it('names a refused voice and reloads nothing', async () => {
      const result = firstValueFrom(page.saveVoice({ replyVoice: 'supertonic:Z9' }));

      http.expectOne({ method: 'GET', url: SETTINGS }).flush(STORED);
      http.expectOne(SETTINGS).flush({ errors: { ReplyVoice: ['x'] } }, { status: 400, statusText: 'Bad Request' });

      expect(await result).toEqual({ errorKey: SpeechSaveErrorKeys.VOICE, sessionEnded: false });
      TestBed.tick();
      expect(speech.refresh).toHaveBeenCalledTimes(1);
      expect(revision.revision()).toBe(0);
    });

    it('reports a session that ended without a text', async () => {
      const result = firstValueFrom(page.saveVoice({ spokenReplies: true }));

      http.expectOne('/api/speech/voice/spoken-replies').flush(null, { status: 401, statusText: 'Unauthorized' });

      expect(await result).toEqual({ errorKey: null, sessionEnded: true });
    });
  });

  it('refuses to save before the settings were read', async () => {
    const result = await firstValueFrom(page.saveVoice({ spokenReplies: true }));

    expect(result.errorKey).toBe('errors.generic');
    http.expectOne(SETTINGS);
  });

  it('speaks the sample through the shared voice and ends the speech when it ends', () => {
    http.expectOne(SETTINGS).flush(STORED);

    page.playSample('Hallo');
    expect(speech.sample).toHaveBeenCalledWith('Hallo');

    TestBed.resetTestingModule();
    expect(speech.stop).toHaveBeenCalled();
  });
});
