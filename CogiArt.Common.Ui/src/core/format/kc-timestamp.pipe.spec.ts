// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { KcTimestampPipe } from './kc-timestamp.pipe';

describe('KcTimestampPipe', () => {
  const pipe = new KcTimestampPipe();
  const value = '2026-11-26T08:30:00Z';

  it('shows date and time in the given language and the browser time zone', () => {
    const expected = (language: string): string =>
      new Intl.DateTimeFormat(language, { dateStyle: 'medium', timeStyle: 'short' }).format(new Date(value));

    expect(pipe.transform(value, 'de')).toBe(expected('de'));
    expect(pipe.transform(value, 'en')).toBe(expected('en'));
    expect(pipe.transform(value, 'en')).toContain('2026');
  });

  it('gives an empty text for null or a value that is no timestamp', () => {
    expect(pipe.transform(null, 'en')).toBe('');
    expect(pipe.transform('not a time', 'en')).toBe('');
  });
});
