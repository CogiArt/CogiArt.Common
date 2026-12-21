// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { isSlowModel } from './is-slow-model.helper';

describe('isSlowModel', () => {
  it.each(['o3-mini', 'o1', 'openai/o3-mini', 'deepseek/deepseek-reasoner', 'deepseek-reasoner', 'qwen3-thinking-2507', 'O4-MINI'])(
    'marks %s as slow',
    (apiModelId) => {
      expect(isSlowModel(apiModelId)).toBe(true);
    },
  );

  it.each(['gpt-5.4', 'ollama-o-model', 'gpt-4o', 'deepseek-chat', 'mistral-large-latest'])('does not mark %s', (apiModelId) => {
    expect(isSlowModel(apiModelId)).toBe(false);
  });
});
