// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { CandidateImportResult } from '../shared/candidate-import-result.interface';
import { ProviderCandidate } from '../shared/provider-candidate.interface';
import { ProviderSaveOutcome } from '../shared/provider-save-outcome.interface';
import { ProviderAddForm } from '../shared/provider-add-form.interface';
import { LlmSettingsPageService } from './llm-settings-page.service';

const PROVIDERS_URL = '/api/llm/providers';
const PROOF = { 'X-Kc-Fresh-Sign-In': 'proof' };
const REFUSALS = [
  [409, 'authenticatorRequired'],
  [403, undefined],
  [429, undefined],
] as const;

const form: ProviderAddForm = {
  providerId: 'my-ai',
  providerName: 'My AI',
  apiKey: '',
  requiresApiKey: true,
  baseUrl: 'https://api.example.org/v1/',
  apiVersion: '',
  isEnabled: false,
  priority: 10,
};

const candidate = (providerId: string): ProviderCandidate => ({
  providerId,
  providerName: providerId,
  baseUrl: 'https://api.example.org/v1/',
  apiVersion: null,
  requiresApiKey: true,
  docsUrl: null,
  source: 'catalog',
  connectivity: 'Reachable',
});

describe('LlmSettingsPageService with the own proof', () => {
  let service: LlmSettingsPageService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [LlmSettingsPageService, provideHttpClient(), provideHttpClientTesting()] });
    service = TestBed.inject(LlmSettingsPageService);
    http = TestBed.inject(HttpTestingController);
  });

  const refuse = (status: number, title: string | undefined) =>
    http
      .expectOne({ method: 'POST', url: PROVIDERS_URL })
      .flush(title ? { title } : null, { status, statusText: 'no', headers: PROOF });

  it.each(REFUSALS.slice(0, 2))('says that a proof is needed, not that the provider exists (%i)', (status, title) => {
    let outcome: ProviderSaveOutcome | undefined;
    service.addProvider(form).subscribe((value) => (outcome = value));

    refuse(status, title);

    expect(outcome?.errorKey).toBe('auth.proof.needed');
  });

  it.each(REFUSALS)('ends an import at the first refusal of the proof (%i)', (status, title) => {
    const results: CandidateImportResult[] = [];
    service.importProviders([candidate('one'), candidate('two'), candidate('three')]).subscribe((value) => results.push(value));

    refuse(status, title);

    expect(results.map((result) => result.status)).toEqual(['failed', 'unproven', 'unproven']);
    expect(results.filter((result) => result.errorKey !== null)).toHaveLength(1);
    http.verify();
  });
});
