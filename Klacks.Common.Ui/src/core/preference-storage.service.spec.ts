// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { TestBed } from '@angular/core/testing';
import { kcTestConfig } from '../testing/kc-test-config.testing';
import { PreferenceStorageService } from './preference-storage.service';

describe('PreferenceStorageService', () => {
  let storage: PreferenceStorageService;

  beforeEach(() => {
    globalThis.localStorage.clear();
    TestBed.configureTestingModule({ providers: [kcTestConfig({ storagePrefix: 'app.' })] });
    storage = TestBed.inject(PreferenceStorageService);
  });

  afterEach(() => {
    vi.restoreAllMocks();
    globalThis.localStorage.clear();
    TestBed.resetTestingModule();
  });

  it('writes and reads the theme and the language under the app prefix', () => {
    storage.write('theme', 'dark');
    storage.write('language', 'de');

    expect(storage.read('theme')).toBe('dark');
    expect(storage.read('language')).toBe('de');
    expect(globalThis.localStorage.getItem('app.theme')).toBe('dark');
    expect(globalThis.localStorage.getItem('app.language')).toBe('de');
  });

  it('removes a value', () => {
    storage.write('theme', 'dark');

    storage.remove('theme');

    expect(storage.read('theme')).toBeNull();
  });

  it('reads, writes and removes nothing, without throwing, when the browser storage throws', () => {
    for (const method of ['getItem', 'setItem', 'removeItem'] as const) {
      vi.spyOn(Storage.prototype, method).mockImplementation(() => {
        throw new Error('blocked');
      });
    }

    expect(() => storage.write('theme', 'dark')).not.toThrow();
    expect(() => storage.remove('theme')).not.toThrow();
    expect(storage.read('theme')).toBeNull();
  });

  it('storage_keys_with_prefix_distill_dot_equal_distills_keys', () => {
    TestBed.resetTestingModule();
    TestBed.configureTestingModule({ providers: [kcTestConfig({ storagePrefix: 'distill.' })] });
    const prefixed = TestBed.inject(PreferenceStorageService);

    for (const key of ['speech-pause-ms', 'talk-mode', 'audio-input-device', 'audio-input-label', 'expandedExplanations'] as const) {
      prefixed.write(key, 'x');
    }

    expect(Object.keys(globalThis.localStorage).sort()).toEqual([
      'distill.audio-input-device',
      'distill.audio-input-label',
      'distill.expandedExplanations',
      'distill.speech-pause-ms',
      'distill.talk-mode',
    ]);
  });

  it('does not accept a key outside the allowed preference keys (compile-level proof)', () => {
    const writeForeignKey = (): void => {
      // @ts-expect-error -- only the theme and the language may be stored
      storage.write('notes', 'a note');
    };

    expect(writeForeignKey).toBeTypeOf('function');
  });
});
