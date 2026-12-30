// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { SpeechSettings } from './speech-settings.interface';
import { SpeechStatus } from './speech-status.interface';
import { TranscriptionResult } from './transcription-result.interface';
import { kcTestConfig } from '../../testing/kc-test-config.testing';
import { DataSpeechService } from './data-speech.service';

describe('DataSpeechService', () => {
  let api: DataSpeechService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(), kcTestConfig()] });
    api = TestBed.inject(DataSpeechService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('reads the settings with a GET and no body', () => {
    let settings: SpeechSettings | null = null;
    api.settings().subscribe((value) => (settings = value));

    const request = http.expectOne('/api/speech/settings');
    request.flush({ engine: 'LocalStt', spokenReplies: true, replyVoice: 'supertonic:F1', aiCorrection: true });

    expect(request.request.method).toBe('GET');
    expect(request.request.body).toBeNull();
    expect(settings).toEqual({ engine: 'LocalStt', spokenReplies: true, replyVoice: 'supertonic:F1', aiCorrection: true });
  });

  it('saves the settings with a PUT of the JSON body', () => {
    let done = false;
    api.updateSettings({ engine: 'None' }).subscribe(() => (done = true));

    const request = http.expectOne('/api/speech/settings');
    request.flush(null, { status: 204, statusText: 'No Content' });

    expect(request.request.method).toBe('PUT');
    expect(request.request.body).toEqual({ engine: 'None' });
    expect(done).toBe(true);
  });

  it('reads the status with a GET', () => {
    let status: SpeechStatus | null = null;
    api.status().subscribe((value) => (status = value));

    const request = http.expectOne('/api/speech/status');
    request.flush({ engine: 'LocalStt', ready: false, reason: 'Unreachable' });

    expect(request.request.method).toBe('GET');
    expect(status).toEqual({ engine: 'LocalStt', ready: false, reason: 'Unreachable' });
  });

  it('posts the raw WAV bytes with the media type audio/wav, the language in the query, no JSON, no multipart', () => {
    const wav = new Blob([new Uint8Array([82, 73, 70, 70])], { type: 'audio/wav' });
    let text = '';
    api.transcribe(wav, 'fr').subscribe((answer) => (text = answer.text));

    const request = http.expectOne('/api/speech/transcribe?language=fr');
    request.flush({ text: 'bonjour', correction: 'skipped' });

    expect(request.request.method).toBe('POST');
    expect(request.request.body).toBe(wav);
    expect(request.request.headers.get('Content-Type')).toBe('audio/wav');
    expect(text).toBe('bonjour');
  });

  it('saves only the switch of the AI correction next to the engine, a partial update', () => {
    api.updateSettings({ engine: 'LocalStt', aiCorrection: false }).subscribe();

    const request = http.expectOne('/api/speech/settings');
    request.flush(null, { status: 204, statusText: 'No Content' });

    expect(request.request.body).toEqual({ engine: 'LocalStt', aiCorrection: false });
  });

  it('asks for the AI correction with correct=true only when the caller wants it', () => {
    const wav = new Blob([new Uint8Array([82, 73, 70, 70])], { type: 'audio/wav' });
    let answer: TranscriptionResult | null = null;
    api.transcribe(wav, 'de', true).subscribe((value) => (answer = value));

    const request = http.expectOne('/api/speech/transcribe?language=de&correct=true');
    request.flush({ text: 'TestApp', correction: 'uncorrected-timeout' });

    expect(request.request.body).toBe(wav);
    expect(answer).toEqual({ text: 'TestApp', correction: 'uncorrected-timeout' });
  });

  it('sends no correct parameter by default, so the microphone test never spends tokens', () => {
    api.transcribe(new Blob([]), 'it').subscribe();

    const request = http.expectOne((candidate) => candidate.url === '/api/speech/transcribe');
    request.flush({ text: '' });

    expect(request.request.params.has('correct')).toBe(false);
    expect(request.request.urlWithParams).toBe('/api/speech/transcribe?language=it');
  });

  it('forbids a cloud model with localOnly=true only when the caller wants it', () => {
    api.transcribe(new Blob([]), 'it', false, true).subscribe();

    http.expectOne('/api/speech/transcribe?language=it&localOnly=true').flush({ text: '', correction: 'skipped' });
  });





  it('sends a transcription once: a failure is not repeated', () => {
    let failed = false;
    api.transcribe(new Blob([]), 'de').subscribe({ error: () => (failed = true) });

    http.expectOne('/api/speech/transcribe?language=de').flush({ kind: 'Unreachable' }, { status: 502, statusText: 'Bad Gateway' });

    expect(failed).toBe(true);
    http.expectNone('/api/speech/transcribe?language=de');
  });

  it('asks below the API base of the app', () => {
    TestBed.resetTestingModule();
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(), kcTestConfig({ apiBase: '/backend' })] });
    const other = TestBed.inject(DataSpeechService);
    const controller = TestBed.inject(HttpTestingController);

    other.status().subscribe();
    other.transcribe(new Blob([]), 'en').subscribe();

    controller.expectOne('/backend/speech/status').flush({ engine: 'None', ready: false, reason: 'NotConfigured', chosenModel: 'Ready' });
    controller.expectOne('/backend/speech/transcribe?language=en').flush({ text: '', correction: 'skipped' });
    controller.verify();
    http = controller;
  });
  it('posts one piece of text as JSON and asks for bytes, and gives the audio back', () => {
    let audio: ArrayBuffer | null = null;
    api.synthesize('Das ist ein Satz.', 'de').subscribe((value) => (audio = value));

    const request = http.expectOne('/api/speech/synthesize');
    request.flush(new Uint8Array([82, 73, 70, 70]).buffer);

    expect(request.request.method).toBe('POST');
    expect(request.request.responseType).toBe('arraybuffer');
    expect(request.request.body).toEqual({ text: 'Das ist ein Satz.', language: 'de' });
    expect((audio as ArrayBuffer | null)?.byteLength).toBe(4);
  });

  it('maps the answer 204 to null, nothing to speak', () => {
    let audio: ArrayBuffer | null | undefined;
    api.synthesize('| a | b |', 'en').subscribe((value) => (audio = value));

    http.expectOne('/api/speech/synthesize').flush(null, { status: 204, statusText: 'No Content' });

    expect(audio).toBeNull();
  });

  it('sends a synthesis once: a failure is not repeated and carries its body as bytes', () => {
    let error: unknown = null;
    api.synthesize('Ein Satz.', 'it').subscribe({ error: (value: unknown) => (error = value) });

    http
      .expectOne('/api/speech/synthesize')
      .flush(Uint8Array.from([...'{"kind":"Busy"}'].map((character) => character.charCodeAt(0))).buffer, {
        status: 429,
        statusText: 'Too Many Requests',
      });

    expect((error as { status: number }).status).toBe(429);
    http.expectNone('/api/speech/synthesize');
  });

  it('reads the voice status with a GET', () => {
    let status: unknown = null;
    api.voiceStatus().subscribe((value) => (status = value));

    const request = http.expectOne('/api/speech/voice');
    request.flush({ ready: true, reason: null, spokenReplies: true, replyVoice: 'supertonic:F1', models: 'Ready' });

    expect(request.request.method).toBe('GET');
    expect(status).toEqual({ ready: true, reason: null, spokenReplies: true, replyVoice: 'supertonic:F1', models: 'Ready' });
  });
});
