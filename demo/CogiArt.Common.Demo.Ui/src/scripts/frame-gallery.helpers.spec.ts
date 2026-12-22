// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { DEFAULT_OUTPUT_DIRECTORY, FRAME_GALLERY_SHOTS, narrowWrapperPage, parseArguments, shotPath } from '../../scripts/frame-gallery.helpers.mjs';

describe('frame gallery script helpers', () => {
  it('photographs light and dark, each wide and narrow, plus the settings page and the other roles', () => {
    expect(FRAME_GALLERY_SHOTS.map((shot) => shot.file)).toEqual([
      'frame-light.png',
      'frame-dark.png',
      'frame-narrow-light.png',
      'frame-narrow-dark.png',
      'frame-settings-light.png',
      'frame-settings-narrow-dark.png',
      'frame-write-dark.png',
      'frame-conduct-light.png',
    ]);
    expect(FRAME_GALLERY_SHOTS.filter((shot) => shot.narrow).map((shot) => shot.width)).toEqual([420, 420, 420]);
  });

  it('puts the open page into the path, so the rail marks it', () => {
    expect(shotPath(FRAME_GALLERY_SHOTS[0])).toBe('/notes?page=frame&theme=light&role=listen');
    expect(shotPath(FRAME_GALLERY_SHOTS[4])).toBe('/settings?page=frame&theme=light&role=listen');
  });

  it('wraps a narrow picture into a frame of the real width, so media queries apply', () => {
    const page = narrowWrapperPage('/notes?page=frame&theme=dark', 420, 800);

    expect(page).toContain('width="420"');
    expect(page).toContain('height="800"');
    expect(page).toContain('src="/notes?page=frame&amp;theme=dark"');
  });

  it('takes the output folder and can skip the build', () => {
    expect(parseArguments([])).toEqual({ out: DEFAULT_OUTPUT_DIRECTORY, skipBuild: false });
    expect(parseArguments(['--out', 'some/folder', '--skip-build'])).toEqual({ out: expect.stringMatching(/some[\\/]folder$/), skipBuild: true });
    expect(() => parseArguments(['--bogus'])).toThrow(/unknown argument/i);
  });
});
