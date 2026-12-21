// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { SpeechGlossary } from './speech-glossary.interface';
import { SpeechGlossaryEntry } from './speech-glossary-entry.interface';
import { kcTestConfig } from '../../testing/kc-test-config.testing';
import { DataSpeechGlossaryService } from './data-speech-glossary.service';

const URL = '/api/speech/glossary';
const ID = '6f1c2b8e-1d2a-4c55-9a7e-0b1f2e3d4c5a';
const BODY = { term: 'Klacksy', mishearings: ['Klaxi', 'Klacksi'] };

describe('DataSpeechGlossaryService', () => {
  let api: DataSpeechGlossaryService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(), kcTestConfig()] });
    api = TestBed.inject(DataSpeechGlossaryService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('reads the built-in and the own entries with a GET', () => {
    let glossary: SpeechGlossary | null = null;
    api.list().subscribe((value) => (glossary = value));

    const request = http.expectOne(URL);
    const answer = { builtIn: [{ term: 'Auditus', mishearings: ['Distil'] }], own: [{ id: ID, ...BODY }] };
    request.flush(answer);

    expect(request.request.method).toBe('GET');
    expect(glossary).toEqual(answer);
  });

  it('adds an entry with a POST of the JSON body, and gives the stored entry back', () => {
    let stored: SpeechGlossaryEntry | null = null;
    api.add(BODY).subscribe((value) => (stored = value));

    const request = http.expectOne(URL);
    request.flush({ id: ID, ...BODY }, { status: 201, statusText: 'Created' });

    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual(BODY);
    expect(stored).toEqual({ id: ID, ...BODY });
  });

  it('changes an entry with a PUT to its id', () => {
    let done = false;
    api.update(ID, BODY).subscribe(() => (done = true));

    const request = http.expectOne(`${URL}/${ID}`);
    request.flush(null, { status: 204, statusText: 'No Content' });

    expect(request.request.method).toBe('PUT');
    expect(request.request.body).toEqual(BODY);
    expect(done).toBe(true);
  });

  it('deletes an entry with a DELETE to its id', () => {
    let done = false;
    api.remove(ID).subscribe(() => (done = true));

    const request = http.expectOne(`${URL}/${ID}`);
    request.flush(null, { status: 204, statusText: 'No Content' });

    expect(request.request.method).toBe('DELETE');
    expect(done).toBe(true);
  });

  it('builds every route below the API base the app configured', () => {
    TestBed.resetTestingModule();
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(), kcTestConfig({ apiBase: '/backend/api' })] });
    const based = TestBed.inject(DataSpeechGlossaryService);
    const basedHttp = TestBed.inject(HttpTestingController);

    based.list().subscribe();
    based.remove(ID).subscribe();

    basedHttp.expectOne('/backend/api/speech/glossary').flush({ builtIn: [], own: [] });
    basedHttp.expectOne(`/backend/api/speech/glossary/${ID}`).flush(null, { status: 204, statusText: 'No Content' });
    basedHttp.verify();
  });

  it('sends a write once: a refusal is not repeated', () => {
    let failed = false;
    api.add(BODY).subscribe({ error: () => (failed = true) });

    http.expectOne(URL).flush(null, { status: 409, statusText: 'Conflict' });

    expect(failed).toBe(true);
    http.expectNone(URL);
  });
});
