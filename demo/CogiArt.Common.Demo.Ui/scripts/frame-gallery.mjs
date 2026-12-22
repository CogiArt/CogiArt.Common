// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Screenshots of the app frame: builds the demo, serves it and photographs the frame page light and dark, wide and narrow (the
 * narrow ones inside an iframe, so their viewport is exactly 420 px and the media queries apply), into
 * artifacts/frame-gallery (git-ignored) or --out. Run it with: npm run frame-gallery
 */
import { mkdirSync } from 'node:fs';
import { join } from 'node:path';
import { FRAME_GALLERY_SHOTS, NARROW_PAGE_PATH, narrowWrapperPage, parseArguments, shotPath } from './frame-gallery.helpers.mjs';
import { failFor, findBrowser, prepareDist, serve, shoot } from './gallery-browser.mjs';

const fail = failFor('frame-gallery');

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
  const server = await serve((address) =>
    address.pathname === NARROW_PAGE_PATH
      ? narrowWrapperPage(address.searchParams.get('src'), Number(address.searchParams.get('width')), Number(address.searchParams.get('height')))
      : null,
  );
  const base = `http://127.0.0.1:${server.address().port}`;
  const profile = join(options.out, '.browser-profile');
  try {
    for (const shot of FRAME_GALLERY_SHOTS) {
      const query = new URLSearchParams({ src: shotPath(shot), width: String(shot.width), height: String(shot.height) });
      const url = shot.narrow ? `${base}${NARROW_PAGE_PATH}?${query}` : `${base}${shotPath(shot)}`;
      await shoot(browser, profile, url, join(options.out, shot.file), shot.width, shot.height, fail);
      console.log(`frame-gallery: ${shot.file}`);
    }
  } finally {
    server.close();
  }
  console.log(`frame-gallery: done, the pictures are in ${options.out}`);
}

main().catch((error) => fail(error.stack ?? String(error)));
