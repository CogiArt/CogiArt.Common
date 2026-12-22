// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Pure helpers of the frame screenshots (scripts/frame-gallery.mjs): the pictures with the page address each one photographs,
 * the wrapper page of the narrow pictures and the command line arguments.
 * @param argv - The arguments after the script name: --out <folder> sets the output folder, --skip-build reuses the last demo build
 */
import { resolve } from 'node:path';

export const DEFAULT_OUTPUT_DIRECTORY = resolve(import.meta.dirname, '..', 'artifacts', 'frame-gallery');
export const NARROW_PAGE_PATH = '/__narrow';
const WIDE = { width: 1200, height: 700, narrow: false };
const NARROW = { width: 420, height: 800, narrow: true };

const picture = (file, size, theme, role, path) => ({ file, theme, role, path, ...size });

export const FRAME_GALLERY_SHOTS = [
  picture('frame-light.png', WIDE, 'light', 'listen', '/notes'),
  picture('frame-dark.png', WIDE, 'dark', 'listen', '/notes'),
  picture('frame-narrow-light.png', NARROW, 'light', 'listen', '/notes'),
  picture('frame-narrow-dark.png', NARROW, 'dark', 'listen', '/notes'),
  picture('frame-settings-light.png', WIDE, 'light', 'listen', '/settings'),
  picture('frame-settings-narrow-dark.png', NARROW, 'dark', 'listen', '/settings'),
  picture('frame-write-dark.png', WIDE, 'dark', 'write', '/notes'),
  picture('frame-conduct-light.png', WIDE, 'light', 'conduct', '/memory'),
];

export function shotPath(shot) {
  return `${shot.path}?page=frame&theme=${shot.theme}&role=${shot.role}`;
}

export function narrowWrapperPage(src, width, height) {
  const escaped = src.replaceAll('&', '&amp;').replaceAll('"', '&quot;');
  return `<!doctype html><body style="margin:0"><iframe src="${escaped}" width="${width}" height="${height}" style="border:0;display:block"></iframe></body>`;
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
