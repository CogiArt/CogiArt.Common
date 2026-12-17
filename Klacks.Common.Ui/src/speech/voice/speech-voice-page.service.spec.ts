// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { firstValueFrom } from 'rxjs';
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
    sample: ReturnType<typeof vi.fn>;
    stop: ReturnType<typeof vi.fn>;
    status: ReturnType<typeof signal<VoiceStatus | null>>;
    refreshing: ReturnType<typeof signal<boolean>>;
    speaking: ReturnType<typeof signal<boolean>>;
    failureKey: ReturnType<typeof signal<string | null>>;
  };
  let revision: SpeechSettingsRevisionService;

  beforeEach(() => {
    speech = {
      refresh: vi.fn(),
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

  it('reads everything again when the recognition card saved', () => {
    http.expectOne(SETTINGS).flush(STORED);

    revision.changed();
    TestBed.tick();

    http.expectOne(SETTINGS).flush(STORED);
    expect(speech.refresh).toHaveBeenCalledTimes(2);
  });

  describe('saveVoice', () => {
    beforeEach(() => http.expectOne(SETTINGS).flush(STORED));

    it('repeats the engine, sends only the changed field, tells the speech cards and reloads', async () => {
      const result = firstValueFrom(page.saveVoice({ spokenReplies: false }));

      const put = http.expectOne(SETTINGS);
      expect(put.request.method).toBe('PUT');
      expect(put.request.body).toEqual({ engine: 'LocalStt', spokenReplies: false });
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

      const put = http.expectOne(SETTINGS);
      expect(put.request.body).toEqual({ engine: 'LocalStt', replyVoice: 'supertonic:M3' });
      put.flush(null, NO_CONTENT);
      await result;
      TestBed.tick();
      http.expectOne(SETTINGS).flush(STORED);
    });

    it('names a refused voice and reloads nothing', async () => {
      const result = firstValueFrom(page.saveVoice({ replyVoice: 'supertonic:Z9' }));

      http.expectOne(SETTINGS).flush({ errors: { ReplyVoice: ['x'] } }, { status: 400, statusText: 'Bad Request' });

      expect(await result).toEqual({ errorKey: SpeechSaveErrorKeys.VOICE, sessionEnded: false });
      TestBed.tick();
      expect(speech.refresh).toHaveBeenCalledTimes(1);
      expect(revision.revision()).toBe(0);
    });

    it('reports a session that ended without a text', async () => {
      const result = firstValueFrom(page.saveVoice({ spokenReplies: true }));

      http.expectOne(SETTINGS).flush(null, { status: 401, statusText: 'Unauthorized' });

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
