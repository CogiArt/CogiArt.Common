// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The screenshot gate of the bar: builds the demo (ng build), serves it from a tiny static server on a free port inside this process, photographs the bar gallery page
 * in light and dark, each with and without the microphone hint and also narrow (phone width), with a headless Edge (or Chrome, or the browser in EDGE_PATH), and writes six PNGs into the output folder
 * (default artifacts/bar-gallery, which git ignores). Exit code 0 only when all six files exist; the folder is printed. Run it with: npm run bar-gallery
 * (options after --: --out <folder>, --skip-build). Look at the PNGs before a bar is reported done.
 */
import { mkdirSync } from 'node:fs';
import { join } from 'node:path';
import { BAR_GALLERY_SHOTS, parseArguments, shotPath } from './bar-gallery.helpers.mjs';
import { failFor, findBrowser, prepareDist, serve, shoot } from './gallery-browser.mjs';

const WINDOW_WIDTH = 1000;
const WINDOW_HEIGHT = 440;
const WINDOW_HEIGHT_HINT = 720;
const fail = failFor('bar-gallery');

async function main() {
  let options;
  try {
    options = parseArguments(process.argv.slice(2));
  } catch (error) {
    fail(error.message);
  }
  const browser = findBrowser(fail);
  prepareDist(options.skipBuild, fail);
  mkdirSync(options.out, { recursive: true });
  const server = await serve();
  const base = `http://127.0.0.1:${server.address().port}`;
  const profile = join(options.out, '.browser-profile');
  try {
    for (const shot of BAR_GALLERY_SHOTS) {
      await shoot(browser, profile, `${base}${shotPath(shot)}`, join(options.out, shot.file), WINDOW_WIDTH, shot.hint ? WINDOW_HEIGHT_HINT : WINDOW_HEIGHT, fail);
      console.log(`bar-gallery: ${shot.file}`);
    }
  } finally {
    server.close();
  }
  console.log(`bar-gallery: done, the pictures are in ${options.out}`);
}

main().catch((error) => fail(error.stack ?? String(error)));
