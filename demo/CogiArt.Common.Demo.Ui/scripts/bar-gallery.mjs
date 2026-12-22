// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The screenshot gate of the bar: builds the demo (ng build), serves it from a tiny static server on a free port inside this process, photographs the bar gallery page
 * in light and dark, each with and without the microphone hint and also narrow (phone width), with a headless Edge (or Chrome, or the browser in EDGE_PATH), and writes six PNGs into the output folder
 * (default artifacts/bar-gallery, which git ignores). Exit code 0 only when all six files exist; the folder is printed. Run it with: npm run bar-gallery
 * (options after --: --out <folder>, --skip-build). Look at the PNGs before a bar is reported done.
 */
import { spawn, spawnSync } from 'node:child_process';
import { existsSync, mkdirSync, readFileSync, statSync } from 'node:fs';
import { createServer } from 'node:http';
import { extname, join, normalize, resolve } from 'node:path';
import { BAR_GALLERY_SHOTS, parseArguments, shotPath } from './bar-gallery.helpers.mjs';

const ROOT = resolve(import.meta.dirname, '..');
const DIST = join(ROOT, 'dist', 'demo');
const NG = join(ROOT, 'node_modules', '@angular', 'cli', 'bin', 'ng.js');
const BROWSERS = [
  process.env.EDGE_PATH,
  'C:\\Program Files (x86)\\Microsoft\\Edge\\Application\\msedge.exe',
  'C:\\Program Files\\Microsoft\\Edge\\Application\\msedge.exe',
  'C:\\Program Files\\Google\\Chrome\\Application\\chrome.exe',
  '/usr/bin/microsoft-edge',
  '/usr/bin/google-chrome',
  '/usr/bin/chromium',
];
const WINDOW_WIDTH = 1000;
const WINDOW_HEIGHT = 440;
const WINDOW_HEIGHT_HINT = 720;
const RENDER_BUDGET_MS = 10000;
const SHOT_TIMEOUT_MS = 120000;
const MIN_PNG_BYTES = 2000;
const NOT_FOUND = 404;
const MIME = { '.html': 'text/html', '.js': 'text/javascript', '.css': 'text/css', '.json': 'application/json', '.svg': 'image/svg+xml', '.ico': 'image/x-icon', '.woff2': 'font/woff2', '.woff': 'font/woff', '.ttf': 'font/ttf' };

function fail(message) {
  console.error(`bar-gallery: ${message}`);
  process.exit(1);
}

function build() {
  const result = spawnSync(process.execPath, [NG, 'build'], { cwd: ROOT, stdio: 'inherit' });
  if (result.status !== 0) fail(`ng build failed (exit ${result.status})`);
}

function serve() {
  const server = createServer((request, response) => {
    const path = decodeURIComponent(new URL(request.url, 'http://localhost').pathname);
    if (path.startsWith('/api/')) {
      response.writeHead(NOT_FOUND).end();
      return;
    }
    const wanted = normalize(join(DIST, path));
    const file = wanted.startsWith(DIST) && existsSync(wanted) && statSync(wanted).isFile() ? wanted : join(DIST, 'index.html');
    response.writeHead(200, { 'Content-Type': MIME[extname(file)] ?? 'application/octet-stream' });
    response.end(readFileSync(file));
  });
  return new Promise((resolveServer) => server.listen(0, '127.0.0.1', () => resolveServer(server)));
}

function shoot(browser, profile, url, target, height) {
  const args = ['--headless', '--disable-gpu', '--hide-scrollbars', '--force-device-scale-factor=1', `--virtual-time-budget=${RENDER_BUDGET_MS}`, `--window-size=${WINDOW_WIDTH},${height}`, `--user-data-dir=${profile}`, `--screenshot=${target}`, url];
  return new Promise((resolveShot) => {
    const child = spawn(browser, args, { stdio: 'ignore' });
    const timer = setTimeout(() => child.kill(), SHOT_TIMEOUT_MS);
    child.on('close', (status) => {
      clearTimeout(timer);
      if (!existsSync(target) || statSync(target).size < MIN_PNG_BYTES) fail(`no screenshot written for ${url} (browser exit ${status})`);
      resolveShot();
    });
    child.on('error', (error) => fail(`browser could not start: ${error.message}`));
  });
}

async function main() {
  let options;
  try {
    options = parseArguments(process.argv.slice(2));
  } catch (error) {
    fail(error.message);
  }
  const browser = BROWSERS.find((candidate) => candidate && existsSync(candidate));
  if (!browser) fail('no Edge or Chrome found; set EDGE_PATH to the browser executable');
  if (!options.skipBuild) build();
  if (!existsSync(join(DIST, 'index.html'))) fail('dist/demo/index.html is missing; run without --skip-build');
  mkdirSync(options.out, { recursive: true });
  const server = await serve();
  const base = `http://127.0.0.1:${server.address().port}`;
  const profile = join(options.out, '.browser-profile');
  try {
    for (const shot of BAR_GALLERY_SHOTS) {
      await shoot(browser, profile, `${base}${shotPath(shot)}`, join(options.out, shot.file), shot.hint ? WINDOW_HEIGHT_HINT : WINDOW_HEIGHT);
      console.log(`bar-gallery: ${shot.file}`);
    }
  } finally {
    server.close();
  }
  console.log(`bar-gallery: done, the pictures are in ${options.out}`);
}

main().catch((error) => fail(error.stack ?? String(error)));
