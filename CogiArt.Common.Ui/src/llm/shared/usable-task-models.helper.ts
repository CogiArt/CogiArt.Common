// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The models a task can be given today: switched on, with a provider that can answer (the rule of providerCanAnswer).
 * @param providers - The AI providers as the API lists them
 * @param models - The configured models as the API lists them
 * @param allowKeyOverPlainHttp - The app's switch for a key over plain http; null while unknown
 */
import { providerCanAnswer } from './default-model-readiness.helper';
import { LlmModel } from './llm-model.interface';
import { LlmProvider } from './llm-provider.interface';

export function usableTaskModels(
  providers: readonly LlmProvider[],
  models: readonly LlmModel[],
  allowKeyOverPlainHttp: boolean | null,
): readonly LlmModel[] {
  const answering = new Set(providers.filter((provider) => providerCanAnswer(provider, allowKeyOverPlainHttp)).map((provider) => provider.providerId));
  return models.filter((model) => model.isEnabled && answering.has(model.providerId));
}
