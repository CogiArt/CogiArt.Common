// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { BAR_GALLERY_SHOTS, DEFAULT_OUTPUT_DIRECTORY, parseArguments, shotPath } from '../../scripts/bar-gallery.helpers.mjs';

describe('bar gallery script helpers', () => {
  it('lists the six screenshots with their file names, theme, hint and narrow state', () => {
    expect(BAR_GALLERY_SHOTS.map((shot) => shot.file)).toEqual([
      'bar-gallery-light.png',
      'bar-gallery-dark.png',
      'bar-gallery-hint-light.png',
      'bar-gallery-hint-dark.png',
      'bar-gallery-narrow-light.png',
      'bar-gallery-narrow-dark.png',
    ]);
    expect(BAR_GALLERY_SHOTS.map((shot) => [shot.theme, shot.hint, shot.narrow])).toEqual([
      ['light', false, false],
      ['dark', false, false],
      ['light', true, false],
      ['dark', true, false],
      ['light', false, true],
      ['dark', false, true],
    ]);
  });

  it('defaults to the ignored artifacts folder and a build', () => {
    expect(parseArguments([])).toEqual({ out: DEFAULT_OUTPUT_DIRECTORY, skipBuild: false });
    expect(DEFAULT_OUTPUT_DIRECTORY).toMatch(/artifacts[\\/]bar-gallery$/);
  });

  it('takes the output folder from --out and can skip the build', () => {
    expect(parseArguments(['--out', 'some/folder', '--skip-build'])).toEqual({ out: expect.stringMatching(/some[\\/]folder$/), skipBuild: true });
  });

  it('rejects an unknown argument and an --out without a value', () => {
    expect(() => parseArguments(['--bogus'])).toThrow(/unknown argument/i);
    expect(() => parseArguments(['--out'])).toThrow(/--out/);
  });

  it('builds the page address of a shot from its theme and hint state', () => {
    expect(BAR_GALLERY_SHOTS.map(shotPath)).toEqual([
      '/?page=bar-gallery&theme=light',
      '/?page=bar-gallery&theme=dark',
      '/?page=bar-gallery&theme=light&hint=1',
      '/?page=bar-gallery&theme=dark&hint=1',
      '/?page=bar-gallery&theme=light&narrow=1',
      '/?page=bar-gallery&theme=dark&narrow=1',
    ]);
  });
});
