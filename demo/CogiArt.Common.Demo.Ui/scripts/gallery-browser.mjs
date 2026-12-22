// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * What the screenshot scripts share: building the demo, serving dist/demo from a tiny static server on a free port inside the
 * calling process (every unknown path gets index.html; /api is not found) and taking one picture with a headless Edge or Chrome.
 * @param name - Prefix of the error messages of the calling script
 * @param extra - Optional handler of the server that returns the HTML for a path of its own, or null
 */
import { spawn, spawnSync } from 'node:child_process';
import { existsSync, readFileSync, statSync } from 'node:fs';
import { createServer } from 'node:http';
import { extname, join, normalize, resolve } from 'node:path';

const ROOT = resolve(import.meta.dirname, '..');
export const DIST = join(ROOT, 'dist', 'demo');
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
const RENDER_BUDGET_MS = 10000;
const SHOT_TIMEOUT_MS = 120000;
const MIN_PNG_BYTES = 2000;
const NOT_FOUND = 404;
const MIME = { '.html': 'text/html', '.js': 'text/javascript', '.css': 'text/css', '.json': 'application/json', '.svg': 'image/svg+xml', '.ico': 'image/x-icon', '.woff2': 'font/woff2', '.woff': 'font/woff', '.ttf': 'font/ttf' };

export function failFor(name) {
  return (message) => {
    console.error(`${name}: ${message}`);
    process.exit(1);
  };
}

export function findBrowser(fail) {
  const browser = BROWSERS.find((candidate) => candidate && existsSync(candidate));
  if (!browser) fail('no Edge or Chrome found; set EDGE_PATH to the browser executable');
  return browser;
}

export function prepareDist(skipBuild, fail) {
  if (!skipBuild) {
    const result = spawnSync(process.execPath, [NG, 'build'], { cwd: ROOT, stdio: 'inherit' });
    if (result.status !== 0) fail(`ng build failed (exit ${result.status})`);
  }
  if (!existsSync(join(DIST, 'index.html'))) fail('dist/demo/index.html is missing; run without --skip-build');
}

export function serve(extra = () => null) {
  const server = createServer((request, response) => {
    const address = new URL(request.url, 'http://localhost');
    const own = extra(address);
    if (own !== null) {
      response.writeHead(200, { 'Content-Type': MIME['.html'] });
      response.end(own);
      return;
    }
    const path = decodeURIComponent(address.pathname);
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

export function shoot(browser, profile, url, target, width, height, fail) {
  const args = ['--headless', '--disable-gpu', '--hide-scrollbars', '--force-device-scale-factor=1', `--virtual-time-budget=${RENDER_BUDGET_MS}`, `--window-size=${width},${height}`, `--user-data-dir=${profile}`, `--screenshot=${target}`, url];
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
