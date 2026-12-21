// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { synthesisErrorKey, synthesisFailureOf } from './synthesis-failure.helper';

const bytes = (value: string): ArrayBuffer => new TextEncoder().encode(value).buffer as ArrayBuffer;

describe('synthesisFailureOf', () => {
  it('gives nothing for 401, the session interceptor takes over', () => {
    expect(synthesisFailureOf(401, null)).toBeNull();
  });

  it.each([
    [0, null, 'Network'],
    [409, '{"kind":"NotConfigured"}', 'NotConfigured'],
    [409, '{"kind":"VoiceNotInstalled"}', 'VoiceNotInstalled'],
    [409, '{"kind":"ModelsInstalling"}', 'ModelsInstalling'],
    [409, '{"kind":"ModelsInstallRetrying"}', 'ModelsInstallRetrying'],
    [409, '{"kind":"ModelsInstallNeedsAdminKey"}', 'ModelsInstallNeedsAdminKey'],
    [409, '{"kind":"ModelsInstallRefused"}', 'ModelsInstallRefused'],
    [409, '{"kind":"Surprise"}', 'NotConfigured'],
    [409, '{"kind":"constructor"}', 'NotConfigured'],
    [409, 'not json', 'NotConfigured'],
    [429, '{"kind":"Busy"}', 'Busy'],
    [502, '{"kind":"Unreachable"}', 'Unreachable'],
    [502, '{"kind":"Refused"}', 'Refused'],
    [502, '{"kind":"BadAnswer"}', 'BadAnswer'],
    [502, '{"kind":"Surprise"}', 'Other'],
    [502, '{}', 'Other'],
    [400, null, 'Rejected'],
    [413, null, 'Rejected'],
    [415, null, 'Rejected'],
    [500, null, 'Other'],
    [403, null, 'Other'],
  ])('status %s with body %s is %s', (status, body, expected) => {
    expect(synthesisFailureOf(status, body === null ? null : bytes(body))).toBe(expected);
  });

  it('reads a body that arrived as an object too, and ignores a body that is too large', () => {
    expect(synthesisFailureOf(409, { kind: 'VoiceNotInstalled' })).toBe('VoiceNotInstalled');
    expect(synthesisFailureOf(409, bytes(`{"kind":"VoiceNotInstalled","pad":"${'x'.repeat(2000)}"}`))).toBe('NotConfigured');
  });

  it('synthesis_failure_reads_no_local_service_from_a_409', () => {
    expect(synthesisFailureOf(409, bytes('{"kind":"NoLocalService"}'))).toBe('NoLocalService');
    expect(synthesisErrorKey('NoLocalService')).toBe('speech.voice-error.no-local-service');
  });

  it('has a translation key for every failure', () => {
    const failures = ['NotConfigured', 'VoiceNotInstalled', 'Busy', 'Unreachable', 'Refused', 'BadAnswer', 'Rejected', 'Network', 'Other'] as const;
    for (const failure of failures) expect(synthesisErrorKey(failure)).toMatch(/^(speech\.voice-error\.|errors\.)/);
    expect(synthesisErrorKey('VoiceNotInstalled')).toBe('speech.voice-error.voice-not-installed');
    expect(synthesisErrorKey('ModelsInstalling')).toBe('speech.models.installing');
    expect(synthesisErrorKey('ModelsInstallRetrying')).toBe('speech.models.retrying');
    expect(synthesisErrorKey('ModelsInstallNeedsAdminKey')).toBe('speech.models.needs-admin-key');
    expect(synthesisErrorKey('ModelsInstallRefused')).toBe('speech.models.refused');
  });
});
