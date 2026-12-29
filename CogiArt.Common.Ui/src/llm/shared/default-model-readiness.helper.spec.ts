// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { LlmModel } from './llm-model.interface';
import { LlmProvider } from './llm-provider.interface';
import { defaultModelProblem, providerCanAnswer } from './default-model-readiness.helper';

const provider = (overrides: Partial<LlmProvider> = {}): LlmProvider => ({
  providerId: 'deepseek',
  providerName: 'DeepSeek',
  baseUrl: 'https://api.deepseek.com/v1/',
  apiVersion: null,
  priority: 10,
  requiresApiKey: true,
  hasApiKey: true,
  isEnabled: true,
  keyUnreadable: false,
  isShared: false,
  ...overrides,
});

const model = (overrides: Partial<LlmModel> = {}): LlmModel => ({
  id: 'id-chat',
  modelId: 'chat',
  modelName: 'Chat',
  apiModelId: 'deepseek-chat',
  providerId: 'deepseek',
  isEnabled: true,
  isDefault: true,
  ...overrides,
});

describe('defaultModelProblem', () => {
  it('finds nothing when the default model and its provider are usable', () => {
    expect(defaultModelProblem([provider()], [model()])).toBeNull();
  });

  it('accepts a local provider over http without a key', () => {
    const local = provider({ providerId: 'ollama', providerName: 'Ollama', baseUrl: 'http://localhost:11434/v1/', requiresApiKey: false, hasApiKey: false });

    expect(defaultModelProblem([local], [model({ providerId: 'ollama' })])).toBeNull();
  });

  it('accepts http to this machine also when a key is needed', () => {
    for (const baseUrl of ['http://127.0.0.1:8080/v1/', 'http://[::1]:8080/v1/', 'http://LOCALHOST/v1/']) {
      expect(defaultModelProblem([provider({ baseUrl })], [model()])).toBeNull();
    }
  });

  it('names a missing default first', () => {
    expect(defaultModelProblem([provider({ isEnabled: false })], [model({ isDefault: false })])).toEqual({
      reasonKey: 'ai-settings.readiness.no-default',
      params: {},
    });
  });

  it('says that there is no model at all instead of asking to choose one', () => {
    expect(defaultModelProblem([], [])).toEqual({ reasonKey: 'ai-settings.readiness.no-model', params: {} });
    expect(defaultModelProblem([provider()], [])?.reasonKey).toBe('ai-settings.readiness.no-model');
  });

  it('names a default model that is switched off', () => {
    expect(defaultModelProblem([provider()], [model({ isEnabled: false })])).toEqual({
      reasonKey: 'ai-settings.readiness.model-off',
      params: { model: 'Chat' },
    });
  });

  it('names a default model whose provider is missing', () => {
    expect(defaultModelProblem([], [model()])).toEqual({ reasonKey: 'ai-settings.readiness.provider-missing', params: { model: 'Chat' } });
  });

  it('names a provider that is switched off', () => {
    expect(defaultModelProblem([provider({ isEnabled: false })], [model()])).toEqual({
      reasonKey: 'ai-settings.readiness.provider-off',
      params: { model: 'Chat', provider: 'DeepSeek' },
    });
  });

  it('names a key that is needed but not stored', () => {
    expect(defaultModelProblem([provider({ hasApiKey: false })], [model()])?.reasonKey).toBe('ai-settings.readiness.key-missing');
  });

  it('names a stored key the server can no longer read, before any address rule', () => {
    expect(defaultModelProblem([provider({ keyUnreadable: true, baseUrl: null })], [model()])).toEqual({
      reasonKey: 'ai-settings.readiness.key-unreadable',
      params: { model: 'Chat', provider: 'DeepSeek' },
    });
  });

  it('does not offer a provider whose stored key the server can no longer read', () => {
    expect(providerCanAnswer(provider(), false)).toBe(true);
    expect(providerCanAnswer(provider({ keyUnreadable: true }), false)).toBe(false);
  });

  it('names a missing address', () => {
    expect(defaultModelProblem([provider({ baseUrl: null })], [model()])?.reasonKey).toBe('ai-settings.readiness.address-missing');
    expect(defaultModelProblem([provider({ baseUrl: '  ' })], [model()])?.reasonKey).toBe('ai-settings.readiness.address-missing');
  });

  it('names an address the server does not allow for a key: plain http to another computer, user info, another scheme', () => {
    for (const baseUrl of ['http://ai.example.com/v1/', 'https://user:secret@api.example.com/', 'ftp://api.example.com/']) {
      expect(defaultModelProblem([provider({ baseUrl })], [model()])?.reasonKey).toBe('ai-settings.readiness.address-not-allowed');
    }
  });

  it('allows plain http to another computer when no key is needed and none is stored', () => {
    const open = provider({ baseUrl: 'http://ai.example.com/v1/', requiresApiKey: false, hasApiKey: false });

    expect(defaultModelProblem([open], [model()])).toBeNull();
    expect(defaultModelProblem([{ ...open, hasApiKey: true }], [model()])?.reasonKey).toBe('ai-settings.readiness.address-not-allowed');
  });

  it('with the app switch accepts a keyed provider over plain http to another computer, never with user info', () => {
    const keyedLan = provider({ baseUrl: 'http://192.168.1.20:8080/v1/' });

    expect(defaultModelProblem([keyedLan], [model()], true)).toBeNull();
    expect(defaultModelProblem([keyedLan], [model()], false)?.reasonKey).toBe('ai-settings.readiness.address-not-allowed');
    expect(defaultModelProblem([provider({ baseUrl: 'http://u:p@192.168.1.20/v1/' })], [model()], true)?.reasonKey).toBe(
      'ai-settings.readiness.address-not-allowed-plain-http',
    );
  });

  it('gives no address warning while the app switch is not known yet', () => {
    expect(defaultModelProblem([provider({ baseUrl: 'http://192.168.1.20:8080/v1/' })], [model()], null)).toBeNull();
    expect(defaultModelProblem([provider({ isEnabled: false })], [model()], null)?.reasonKey).toBe('ai-settings.readiness.provider-off');
  });

  it('says nothing about an address it cannot read, rather than a wrong warning', () => {
    expect(defaultModelProblem([provider({ baseUrl: 'not a url' })], [model()])).toBeNull();
  });
});
