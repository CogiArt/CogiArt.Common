// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Walks through the sign-in at the house in a plain browser: builds the demo, serves it twice (as the app and as the house, on two
 * ports, so on two origins) with stand-in answers for both servers, drives a headless Edge or Chrome of its own over the DevTools
 * protocol and photographs the states into artifacts/house-way-walk (git-ignored). The answers of the servers are invented here;
 * only the pages are real. Run it with: npm run house-way-walk [-- --skip-build]
 */
import { spawn } from 'node:child_process';
import { randomBytes } from 'node:crypto';
import { existsSync, mkdirSync, readFileSync, rmSync, statSync, writeFileSync } from 'node:fs';
import { createServer } from 'node:http';
import { extname, join, normalize, resolve } from 'node:path';
import { DIST, failFor, findBrowser, prepareDist } from './gallery-browser.mjs';

const OUT = resolve(import.meta.dirname, '..', 'artifacts', 'house-way-walk');
const WAIT_MS = 15000;
const POLL_MS = 100;
const MIME = { '.html': 'text/html', '.js': 'text/javascript', '.css': 'text/css', '.json': 'application/json', '.svg': 'image/svg+xml', '.woff2': 'font/woff2' };
const fail = failFor('house-way-walk');
const sleep = (ms) => new Promise((done) => setTimeout(done, ms));
const hex = () => randomBytes(16).toString('hex');

const state = { signedIn: false, finish: 'ok', kind: 'open', calls: [] };
const session = (signedIn) => ({
  state: signedIn ? 'SignedIn' : 'SignedOut',
  passwordMinLength: 12,
  passwordMaxLength: 256,
  setupCodeRequired: false,
  secondFactorRequired: false,
  passkeysEnabled: false,
  serverMode: false,
  signInAtHouse: true,
});

function serve(answer) {
  const server = createServer((request, response) => {
    const path = decodeURIComponent(new URL(request.url, 'http://localhost').pathname);
    if (path.startsWith('/api/')) {
      let body = '';
      request.on('data', (chunk) => (body += chunk));
      request.on('end', () => {
        const [status, json] = answer(request.method, path.slice(4), body === '' ? null : JSON.parse(body));
        response.writeHead(status, { 'Content-Type': 'application/json' });
        response.end(json === null ? undefined : JSON.stringify(json));
      });
      return;
    }
    const wanted = normalize(join(DIST, path));
    const file = wanted.startsWith(DIST) && existsSync(wanted) && statSync(wanted).isFile() ? wanted : join(DIST, 'index.html');
    response.writeHead(200, { 'Content-Type': MIME[extname(file)] ?? 'application/octet-stream' });
    response.end(readFileSync(file));
  });
  return new Promise((done) => server.listen(0, '127.0.0.1', () => done(server)));
}

async function connect(browser, profile) {
  const child = spawn(browser, ['--headless=new', '--disable-gpu', '--remote-debugging-port=0', '--no-first-run', '--lang=en-US', `--user-data-dir=${profile}`, 'about:blank'], { stdio: 'ignore' });
  const portFile = join(profile, 'DevToolsActivePort');
  for (let waited = 0; !existsSync(portFile) && waited < WAIT_MS; waited += POLL_MS) await sleep(POLL_MS);
  const [port, path] = readFileSync(portFile, 'utf8').split('\n');
  const socket = new WebSocket(`ws://127.0.0.1:${port}${path}`);
  await new Promise((done, broken) => {
    socket.onopen = done;
    socket.onerror = broken;
  });
  let next = 0;
  const open = new Map();
  socket.onmessage = ({ data }) => {
    const message = JSON.parse(data);
    const waiting = open.get(message.id);
    if (!waiting) return;
    open.delete(message.id);
    if (message.error) waiting.broken(new Error(message.error.message));
    else waiting.done(message.result);
  };
  const send = (method, params = {}, sessionId = undefined) =>
    new Promise((done, broken) => {
      open.set(++next, { done, broken });
      socket.send(JSON.stringify({ id: next, method, params, sessionId }));
    });
  const stop = async () => {
    await send('Browser.close').catch(() => child.kill());
  };
  return { send, stop };
}

async function tab(cdp, url) {
  const { targetId } = await cdp.send('Target.createTarget', { url: 'about:blank' });
  const { sessionId } = await cdp.send('Target.attachToTarget', { targetId, flatten: true });
  const send = (method, params) => cdp.send(method, params, sessionId);
  await send('Page.enable');
  await send('Network.enable');
  const { userAgent } = await cdp.send('Browser.getVersion');
  await send('Network.setUserAgentOverride', { userAgent: userAgent.replace('Headless', ''), acceptLanguage: 'en-US' });
  await send('Emulation.setDeviceMetricsOverride', { width: 800, height: 520, deviceScaleFactor: 1, mobile: false });
  const read = async (expression) => (await send('Runtime.evaluate', { expression, returnByValue: true, awaitPromise: true })).result.value;
  const until = async (expression, what) => {
    for (let waited = 0; waited < WAIT_MS; waited += POLL_MS) {
      if (await read(expression).catch(() => false)) return;
      await sleep(POLL_MS);
    }
    const seen = await read(`location.href + ' | ' + document.body.innerText`).catch(() => '(gone)');
    throw new Error(`timed out: ${what}; page: ${seen}`);
  };
  const text = (wanted) => until(`document.body.innerText.includes(${JSON.stringify(wanted)})`, `text "${wanted}"`);
  const click = async (id) => {
    await until(`!!document.querySelector('#${id}:not([disabled])')`, `button #${id}`);
    await read(`document.querySelector('#${id}').click()`);
  };
  const go = (to) => send('Page.navigate', { url: to });
  const back = async () => {
    const { currentIndex, entries } = await send('Page.getNavigationHistory');
    await send('Page.navigateToHistoryEntry', { entryId: entries[currentIndex - 1].id });
    await sleep(600);
  };
  const reload = async () => {
    await send('Page.reload');
    await sleep(600);
  };
  const shot = async (name) => {
    const { data } = await send('Page.captureScreenshot', { format: 'png' });
    writeFileSync(join(OUT, `${name}.png`), Buffer.from(data, 'base64'));
  };
  const address = () => read('location.pathname + location.search + location.hash');
  await go(url);
  return { targetId, read, until, text, click, go, back, reload, shot, address };
}

async function main() {
  const browser = findBrowser(fail);
  prepareDist(process.argv.includes('--skip-build'), fail);
  rmSync(OUT, { recursive: true, force: true });
  mkdirSync(OUT, { recursive: true });

  let app;
  let house;
  const origin = (server) => `http://127.0.0.1:${server.address().port}`;
  app = await serve((method, path, body) => {
    state.calls.push(`app ${method} ${path}`);
    if (path === '/session') return [200, session(state.signedIn)];
    if (path === '/app-link/sign-in/source') return [200, { name: 'Our house', returnOrigin: origin(app) }];
    if (path === '/app-link/sign-in/start' || path === '/app-link/sign-in/fresh/start') {
      state.kind = path.includes('fresh') ? 'fresh' : 'open';
      // As the app's server writes it: a Guid with hyphens here, 32 hex characters in the request.
      const attemptId = hex();
      return [200, { attemptId: attemptId.replace(/^(.{8})(.{4})(.{4})(.{4})/, '$1-$2-$3-$4-'), request: `cogiart-signin1.${hex()}.${attemptId}.${hex()}${hex()}.${state.kind}`, housePage: `${origin(house)}/allow` }];
    }
    if (path === '/app-link/sign-in/finish') {
      if (state.finish !== 'ok') return [409, { reason: state.finish }];
      if (state.kind === 'fresh') return [200, { kind: 'fresh' }];
      state.signedIn = true;
      return [204, null];
    }
    return [404, null];
  });
  house = await serve((method, path) => {
    state.calls.push(`house ${method} ${path}`);
    if (path === '/session') return [200, session(true)];
    if (path === '/app-link/sign-in/approve' || path === '/app-link/sign-in/approve-fresh') {
      return [200, { status: 'done', release: randomBytes(32).toString('base64url'), returnAddress: `${origin(app)}/from-house` }];
    }
    if (path === '/app-link/sign-in/refuse') return [200, { returnAddress: `${origin(app)}/from-house` }];
    return [404, null];
  });
  const APP = origin(app);
  const HOUSE = origin(house);
  const profile = join(OUT, '.browser-profile');
  const cdp = await connect(browser, profile);
  const results = [];
  const scenario = async (name, run) => {
    Object.assign(state, { signedIn: false, finish: 'ok', calls: [] });
    try {
      results.push(`ok   ${name}: ${await run()}`);
    } catch (error) {
      results.push(`FAIL ${name}: ${error.message.slice(0, 400)}`);
    }
  };
  const toHouse = async (page) => {
    await page.click('kc-house-sign-in');
    await page.until(`location.origin === '${HOUSE}' && !!document.querySelector('#demo-house-allow')`, 'the house page with the request');
  };
  const signedIn = (page) => page.until(`location.origin === '${APP}' && !!document.querySelector('#demo-sign-out')`, 'signed in at the app');

  await scenario('there and back', async () => {
    const page = await tab(cdp, `${APP}/`);
    await page.text('You will be taken to');
    await page.shot('01-sign-in-card');
    await toHouse(page);
    const atHouse = await page.address();
    await page.shot('02-house');
    await page.click('demo-house-allow');
    await signedIn(page);
    await page.shot('03-signed-in');
    const end = await page.address();
    const kept = await page.read('sessionStorage.length');
    await page.back();
    const afterBack = `${await page.read('location.origin')}${await page.address()}`;
    await page.shot('04-back-after-sign-in');
    return `house address ${atHouse}, end ${end}, stored entries ${kept}, Back leads to ${afterBack.replace(APP, 'app').replace(HOUSE, 'house')}`;
  });

  await scenario('return target of the login route', async () => {
    const page = await tab(cdp, `${APP}/login?returnUrl=%2Fnotes%3Fopen%3D1`);
    await toHouse(page);
    await page.click('demo-house-allow');
    await signedIn(page);
    return `end ${await page.address()}`;
  });

  await scenario('Back on the house page', async () => {
    const page = await tab(cdp, `${APP}/`);
    await toHouse(page);
    await page.back();
    await page.until(`location.origin === '${APP}' && !!document.querySelector('#kc-house-sign-in:not([disabled])')`, 'the card again');
    await page.shot('05-back-from-house');
    await toHouse(page);
    return 'the card is usable again and a second start reaches the house';
  });

  await scenario('a proof refused, then reload and Back', async () => {
    const page = await tab(cdp, `${APP}/`);
    await toHouse(page);
    if (await page.read(`!!document.querySelector('#demo-house-refuse')`)) throw new Error('a sign-in offers "That was not me"');
    state.signedIn = true;
    const value = hex();
    const first = await tab(cdp, `${APP}/`);
    await first.until(`!!document.querySelector('#demo-sign-out')`, 'signed in');
    await first.read(`(() => {
      const channel = new BroadcastChannel('kc-house');
      channel.onmessage = ({ data }) => { if (data.type === 'who' && data.value === '${value}') channel.postMessage({ type: 'yes', value: data.value }); };
    })()`);
    const second = await tab(cdp, `${APP}/from-house#start.${value}`);
    await second.click('demo-house-refuse');
    await second.text('Nothing was allowed.');
    await second.shot('06-refused');
    const seen = await second.address();
    await second.reload();
    await second.text('no longer valid');
    await second.shot('07-reload-after-refused');
    await second.back();
    return `address ${seen}, reload says "no longer valid", Back leads to ${await second.address()}`;
  });

  await scenario('expired at the house', async () => {
    const page = await tab(cdp, `${APP}/`);
    await toHouse(page);
    await page.click('demo-house-expire');
    await page.text('This request has expired');
    await page.shot('08-expired-at-house');
    await page.reload();
    await page.text('There is no request.');
    return 'expired is shown; after a reload there is no request';
  });

  await scenario('the yes expired before the app collected it', async () => {
    const page = await tab(cdp, `${APP}/`);
    await toHouse(page);
    state.finish = 'start-again';
    await page.click('demo-house-allow');
    await page.text('no longer valid');
    await page.shot('09-start-again');
    return `address ${await page.address()}`;
  });

  await scenario('house unreachable, try again, reload', async () => {
    const page = await tab(cdp, `${APP}/`);
    await toHouse(page);
    state.finish = 'unreachable';
    await page.click('demo-house-allow');
    await page.text('cannot be reached');
    await page.shot('10-unreachable');
    await page.click('kc-house-retry');
    await page.text('cannot be reached');
    const finishes = state.calls.filter((call) => call.endsWith('/finish')).length;
    await page.reload();
    await page.text('no longer valid');
    await page.shot('11-reload-while-unreachable');
    return `${finishes} finish calls after one retry; a reload loses the release and says "no longer valid"`;
  });

  await scenario('a change of the hash on the open return page', async () => {
    const page = await tab(cdp, `${APP}/from-house`);
    await page.text('no longer valid');
    await page.read(`location.hash = 'kc1=${'a'.repeat(32)}.${'R'.repeat(43)}'`);
    await sleep(500);
    return `address ${await page.address()}`;
  });

  await scenario('second tab of a proof with a waiting dialog', async () => {
    state.signedIn = true;
    const value = hex();
    const first = await tab(cdp, `${APP}/`);
    await first.until(`!!document.querySelector('#demo-sign-out')`, 'signed in');
    await first.read(`(() => {
      window.heard = [];
      const channel = new BroadcastChannel('kc-house');
      let answered = false;
      channel.onmessage = ({ data }) => {
        window.heard.push(data);
        if (data.type === 'who' && data.value === '${value}' && !answered) { answered = true; channel.postMessage({ type: 'yes', value: data.value }); }
      };
    })()`);
    const second = await tab(cdp, `${APP}/from-house#start.${value}`);
    await second.until(`location.origin === '${HOUSE}' && !!document.querySelector('#demo-house-allow')`, 'the house without a click');
    await second.shot('12-proof-at-house');
    await second.click('demo-house-allow');
    await first.until(`window.heard.some((message) => message.type === 'fresh')`, 'the fresh message');
    await sleep(500);
    const { targetInfos } = await cdp.send('Target.getTargets');
    const closed = !targetInfos.some((target) => target.targetId === second.targetId);
    if (!closed) await second.shot('13-proof-done');
    const heard = await first.read(`window.heard.map((message) => message.type).join(', ')`);
    return `first tab heard ${heard}; second tab ${closed ? 'closed itself' : 'stayed: ' + (await second.read('document.body.innerText'))}`;
  });

  await scenario('second tab without a waiting dialog', async () => {
    state.signedIn = true;
    const page = await tab(cdp, `${APP}/from-house#start.${hex()}`);
    await page.text('Continue to');
    await page.shot('14-proof-without-dialog');
    const before = state.calls.filter((call) => call.endsWith('/fresh/start')).length;
    await page.click('kc-house-continue');
    await page.until(`location.origin === '${HOUSE}'`, 'the house after the click');
    return `no start before the click (${before}), the click leads to the house`;
  });

  await cdp.stop();
  app.close();
  house.close();
  app.closeAllConnections();
  house.closeAllConnections();
  console.log(results.join('\n'));
  console.log(`house-way-walk: the pictures are in ${OUT}`);
  if (results.some((line) => line.startsWith('FAIL'))) process.exit(1);
}

main().catch((error) => fail(error.stack ?? String(error)));
