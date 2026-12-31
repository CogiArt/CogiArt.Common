// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { LanguageService } from '../../../language';
import { settle, textOf } from '../../../testing/dom.testing';
import { kcTestConfig } from '../../../testing/kc-test-config.testing';
import { kcTestTranslation, useEnglish } from '../../../testing/kc-translation.testing';
import { LlmDailyUsage } from '../../shared/llm-daily-usage.interface';
import { KcLlmUsageLineComponent } from './kc-llm-usage-line.component';
import { llmUsageLine } from './llm-usage-line.helper';

const URL = '/api/llm/usage/today';
const usageOf = (overrides: Partial<LlmDailyUsage> = {}): LlmDailyUsage => ({
  counted: true,
  inputTokens: 1200,
  outputTokens: 34,
  calls: 2,
  failedCalls: 0,
  estimatedCalls: 0,
  ...overrides,
});

describe('KcLlmUsageLineComponent', () => {
  let fixture: ComponentFixture<KcLlmUsageLineComponent>;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      imports: [KcLlmUsageLineComponent],
      providers: [provideHttpClient(), provideHttpClientTesting(), kcTestConfig(), kcTestTranslation()],
    });
    useEnglish();
    TestBed.inject(LanguageService).language.set('en');
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(KcLlmUsageLineComponent);
  });

  afterEach(() => http.verify());

  const shown = async (usage: LlmDailyUsage): Promise<string> => {
    await settle(fixture);
    http.expectOne(URL).flush(usage);
    await settle(fixture);
    return textOf(fixture.nativeElement as HTMLElement);
  };

  it('says the tokens and calls of today in the number format of the language', async () => {
    expect(await shown(usageOf())).toBe('Used today: 1,234 tokens in 2 calls.');
  });

  it('uses the singular for one token and one call', async () => {
    expect(await shown(usageOf({ inputTokens: 1, outputTokens: 0, calls: 1 }))).toBe('Used today: 1 token in 1 call.');
  });

  it('adds the estimated and the failed calls', async () => {
    expect(await shown(usageOf({ estimatedCalls: 2, failedCalls: 1 }))).toBe(
      'Used today: 1,234 tokens in 2 calls. Estimated calls: 2. Failed calls: 1.',
    );
  });

  it('shows nothing when the app does not count', async () => {
    expect(await shown(usageOf({ counted: false }))).toBe('');
  });

  it('shows nothing, and no error, when the reading fails', async () => {
    await settle(fixture);
    http.expectOne(URL).flush('', { status: 500, statusText: 'Server Error' });
    await settle(fixture);
    expect(textOf(fixture.nativeElement as HTMLElement)).toBe('');
  });

});

describe('llmUsageLine', () => {
  it('formats German numbers and picks the singular by the rules of the language', () => {
    const german = llmUsageLine(usageOf(), 'de');
    expect(german?.tokens).toEqual({ key: 'ai-settings.usage.tokens', count: '1.234' });
    expect(llmUsageLine(usageOf({ inputTokens: 0, outputTokens: 0, calls: 0 }), 'fr')?.calls.key).toBe('ai-settings.usage.calls-one');
  });
});
