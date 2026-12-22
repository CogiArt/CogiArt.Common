// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Pure helpers of the bar gallery screenshot gate (scripts/bar-gallery.mjs): the six screenshots with the page address each one photographs, and the command line arguments.
 * @param argv - The arguments after the script name: --out <folder> sets the output folder, --skip-build reuses the last demo build in dist/demo
 */
import { resolve } from 'node:path';

export const DEFAULT_OUTPUT_DIRECTORY = resolve(import.meta.dirname, '..', 'artifacts', 'bar-gallery');
export const GALLERY_PAGE_PATH = '/?page=bar-gallery';

export const BAR_GALLERY_SHOTS = [
  { file: 'bar-gallery-light.png', theme: 'light', hint: false, narrow: false },
  { file: 'bar-gallery-dark.png', theme: 'dark', hint: false, narrow: false },
  { file: 'bar-gallery-hint-light.png', theme: 'light', hint: true, narrow: false },
  { file: 'bar-gallery-hint-dark.png', theme: 'dark', hint: true, narrow: false },
  { file: 'bar-gallery-narrow-light.png', theme: 'light', hint: false, narrow: true },
  { file: 'bar-gallery-narrow-dark.png', theme: 'dark', hint: false, narrow: true },
];

export function shotPath(shot) {
  return `${GALLERY_PAGE_PATH}&theme=${shot.theme}${shot.hint ? '&hint=1' : ''}${shot.narrow ? '&narrow=1' : ''}`;
}

export function parseArguments(argv) {
  const options = { out: DEFAULT_OUTPUT_DIRECTORY, skipBuild: false };
  for (let index = 0; index < argv.length; index++) {
    const argument = argv[index];
    if (argument === '--skip-build') {
      options.skipBuild = true;
    } else if (argument === '--out') {
      const value = argv[++index];
      if (value === undefined || value.startsWith('--')) throw new Error('--out needs a folder');
      options.out = resolve(value);
    } else {
      throw new Error(`Unknown argument: ${argument}`);
    }
  }
  return options;
}
