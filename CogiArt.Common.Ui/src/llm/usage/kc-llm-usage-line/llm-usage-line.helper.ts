// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Words today's count for the UI language: numbers in its format and the singular where its plural rules ask for it.
 * @param usage - The count the API answered; null before the answer or when reading failed
 * @param language - UI language
 */
import { LlmDailyUsage } from '../../shared/llm-daily-usage.interface';
import { LlmUsageLinePart } from './llm-usage-line-part.interface';
import { LlmUsageLine } from './llm-usage-line.interface';

const KEYS = 'ai-settings.usage.';

export function llmUsageLine(usage: LlmDailyUsage | null, language: string): LlmUsageLine | null {
  if (usage?.counted !== true) return null;
  const numbers = new Intl.NumberFormat(language);
  const plurals = new Intl.PluralRules(language);
  const counted = (name: string, count: number): LlmUsageLinePart => ({
    key: `${KEYS}${name}${plurals.select(count) === 'one' ? '-one' : ''}`,
    count: numbers.format(count),
  });
  const extra = (name: string, count: number): LlmUsageLinePart | null =>
    count > 0 ? { key: `${KEYS}${name}`, count: numbers.format(count) } : null;
  return {
    tokens: counted('tokens', usage.inputTokens + usage.outputTokens),
    calls: counted('calls', usage.calls),
    estimated: extra('estimated', usage.estimatedCalls),
    failed: extra('failed', usage.failedCalls),
  };
}
