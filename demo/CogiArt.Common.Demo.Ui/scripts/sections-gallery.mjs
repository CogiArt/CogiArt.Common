// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Screenshots of the section outline: builds the demo, serves it and photographs the sections page with rows, with a silent app
 * and as a plain browser, light and dark, wide and narrow (420 px inside an iframe), into artifacts/sections-gallery
 * (git-ignored) or --out. Run it with: npm run sections-gallery
 */
import { mkdirSync } from 'node:fs';
import { join, resolve } from 'node:path';
import { DEFAULT_OUTPUT_DIRECTORY, NARROW_PAGE_PATH, narrowWrapperPage, parseArguments } from './frame-gallery.helpers.mjs';
import { failFor, findBrowser, prepareDist, serve, shoot } from './gallery-browser.mjs';

const OWN_OUTPUT_DIRECTORY = resolve(import.meta.dirname, '..', 'artifacts', 'sections-gallery');
const SIZES = [
  { name: 'wide', width: 1200, height: 800, narrow: false },
  { name: 'narrow', width: 420, height: 800, narrow: true },
];
const VARIANTS = ['rows', 'silent', 'plain'];
const THEMES = ['light', 'dark'];

const fail = failFor('sections-gallery');

async function main() {
  const options = parseArguments(process.argv.slice(2));
  const out = options.out === DEFAULT_OUTPUT_DIRECTORY ? OWN_OUTPUT_DIRECTORY : options.out;
  const browser = findBrowser(fail);
  prepareDist(options.skipBuild, fail);
  mkdirSync(out, { recursive: true });
  const server = await serve((address) =>
    address.pathname === NARROW_PAGE_PATH
      ? narrowWrapperPage(address.searchParams.get('src'), Number(address.searchParams.get('width')), Number(address.searchParams.get('height')))
      : null,
  );
  const base = `http://127.0.0.1:${server.address().port}`;
  const profile = join(out, '.browser-profile');
  try {
    for (const size of SIZES) {
      for (const variant of VARIANTS) {
        for (const theme of THEMES) {
          const file = `sections-${variant}-${size.name}-${theme}.png`;
          const page = `/settings?page=sections&variant=${variant}&theme=${theme}`;
          const wrapped = new URLSearchParams({ src: page, width: String(size.width), height: String(size.height) });
          const url = size.narrow ? `${base}${NARROW_PAGE_PATH}?${wrapped}` : `${base}${page}`;
          await shoot(browser, profile, url, join(out, file), size.width, size.height, fail);
          console.log(`sections-gallery: ${file}`);
        }
      }
    }
  } finally {
    server.close();
  }
  console.log(`sections-gallery: done, the pictures are in ${out}`);
}

main().catch((error) => fail(error.stack ?? String(error)));
