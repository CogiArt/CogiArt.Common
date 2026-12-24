// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Walks through the sign-in at the house with the real server: two demo APIs (house and app) with databases of their own, created
 * for this run and dropped at its end, paired on the command line, each behind a small proxy that serves the built demo UI, and a
 * headless Edge or Chrome of its own. Needs a built demo API and demo UI, the PostgreSQL of the demo's settings and psql (PSQL
 * names it, else it is taken from the path). One sensitive step is closed without
 * the proof at the house and open with it. The database login is the one of the demo's appsettings; passwords of the owners are
 * made up for the run and nothing secret is printed or kept. Run it with: npm run house-way-real-walk
 */
import { spawn, spawnSync } from 'node:child_process';
import { createHmac, randomBytes } from 'node:crypto';
import { existsSync, mkdirSync, mkdtempSync, readFileSync, rmSync, statSync, writeFileSync } from 'node:fs';
import { createServer, request as forward } from 'node:http';
import { tmpdir } from 'node:os';
import { extname, join, normalize, resolve } from 'node:path';

const UI = resolve(import.meta.dirname, '..');
const API = resolve(UI, '..', 'CogiArt.Common.Demo.Api');
const BIN = join(API, 'bin', 'Debug', 'net10.0');
const DLL = join(BIN, 'CogiArt.Common.Demo.Api.dll');
const OUT = join(UI, 'artifacts', 'house-way-real-walk');
const PSQL = process.env.PSQL ?? 'psql';
const settings = readFileSync(join(API, 'appsettings.json'), 'utf8').replace(/^\uFEFF/, '');
const DATABASE = Object.fromEntries(JSON.parse(settings).ConnectionStrings.Default.split(';').filter(Boolean).map((part) => part.split(/=(.*)/s).slice(0, 2)));
const { DIST, findBrowser, failFor } = await import('./gallery-browser.mjs');
const sleep = (ms) => new Promise((done) => setTimeout(done, ms));
const run = randomBytes(4).toString('hex');
const DB_HOUSE = `cogiart_walk_house_${run}`;
const DB_APP = `cogiart_walk_app_${run}`;
const PASSWORD = `walk ${randomBytes(9).toString('base64url')}`;
const MIME = { '.html': 'text/html', '.js': 'text/javascript', '.css': 'text/css', '.json': 'application/json', '.woff2': 'font/woff2' };
const switches = { houseDown: false, doubleFinish: false };
const seen = [];

function proxy(backend, side) {
  return createServer((request, response) => {
    const path = new URL(request.url, 'http://x').pathname;
    if (!path.startsWith('/api/')) {
      const wanted = normalize(join(DIST, path));
      const file = wanted.startsWith(DIST) && existsSync(wanted) && statSync(wanted).isFile() ? wanted : join(DIST, 'index.html');
      response.writeHead(200, { 'Content-Type': MIME[extname(file)] ?? 'application/octet-stream' });
      return response.end(readFileSync(file));
    }
    const fromBrowser = request.headers['sec-fetch-mode'] !== undefined;
    if (side === 'house' && switches.houseDown && !fromBrowser) return request.socket.destroy();
    const chunks = [];
    request.on('data', (chunk) => chunks.push(chunk));
    request.on('end', () => {
      const body = Buffer.concat(chunks);
      const send = (answer) => {
        const up = forward({ host: '127.0.0.1', port: backend, method: request.method, path: request.url, headers: request.headers }, (back) => {
          const parts = [];
          back.on('data', (part) => parts.push(part));
          back.on('end', () => answer(back, Buffer.concat(parts)));
        });
        up.on('error', () => response.destroy());
        up.end(body);
      };
      const note = (status, text) => {
        if (path.includes('sign-in')) seen.push(`${side}${fromBrowser ? '' : '(server)'} ${path.split('sign-in/')[1]} ${status}${status >= 400 ? ' ' + text.slice(0, 80) : ''}`);
      };
      const relay = (back, data) => {
        note(back.statusCode, data.toString());
        response.writeHead(back.statusCode, back.headers);
        response.end(data);
      };
      if (switches.doubleFinish && path.endsWith('/sign-in/finish')) {
        switches.doubleFinish = false;
        const answers = [];
        const collect = (back, data) => {
          answers.push([back, data]);
          if (answers.length < 2) return;
          seen.push(`finish twice at once -> ${answers.map(([answer, text]) => `${answer.statusCode} ${text}`).join(' | ')}`);
          const [best] = [...answers].sort(([a], [b]) => a.statusCode - b.statusCode);
          relay(...best);
        };
        send(collect);
        send(collect);
        return;
      }
      send(relay);
    });
  });
}

const listen = (server) => new Promise((done) => server.listen(0, '127.0.0.1', () => done(server.address().port)));
const freePort = async () => {
  const server = createServer();
  const port = await listen(server);
  await new Promise((done) => server.close(done));
  return port;
};

const psql = (database, sql) => {
  const result = spawnSync(PSQL, ['-h', DATABASE.Host, '-p', DATABASE.Port, '-U', DATABASE.Username, '-d', database, '-v', 'ON_ERROR_STOP=1', '-tAc', sql], { env: { ...process.env, PGPASSWORD: DATABASE.Password }, encoding: 'utf8' });
  if (result.status !== 0) throw new Error(`psql failed: ${result.stderr}`);
  return result.stdout.trim();
};

const environment = (role, database, address, returnOrigin, port) => ({
  ...process.env,
  Demo__SignIn__Role: role,
  Demo__SignIn__Address: address,
  Demo__SignIn__ReturnOrigin: returnOrigin,
  [`ConnectionStrings__SignIn${role}`]: Object.entries({ ...DATABASE, Database: database }).map(([key, value]) => `${key}=${value}`).join(';'),
  Kestrel__Endpoints__Http__Url: `http://127.0.0.1:${port}`,
});

const BASE32 = 'ABCDEFGHIJKLMNOPQRSTUVWXYZ234567';
function totp(secret, step) {
  const bits = [...secret.replace(/=+$/, '').toUpperCase()].map((c) => BASE32.indexOf(c).toString(2).padStart(5, '0')).join('');
  const key = Buffer.from(bits.match(/.{8}/g).map((byte) => parseInt(byte, 2)));
  const counter = Buffer.alloc(8);
  counter.writeBigUInt64BE(BigInt(step));
  const hash = createHmac('sha1', key).update(counter).digest();
  const offset = hash[19] & 15;
  return String((hash.readUInt32BE(offset) & 0x7fffffff) % 1000000).padStart(6, '0');
}

async function call(origin, method, path, body, cookie, proof) {
  const headers = { 'X-Kc-Demo-Request': '1', 'Sec-Fetch-Site': 'same-origin', 'Sec-Fetch-Mode': 'cors', Origin: origin, 'Content-Type': 'application/json' };
  if (cookie) headers.Cookie = cookie;
  if (proof) headers.Authorization = `KcProof ${Buffer.from(JSON.stringify(proof)).toString('base64url')}`;
  const answer = await fetch(`${origin}/api${path}`, { method, headers, body: body === undefined ? undefined : JSON.stringify(body) });
  const text = await answer.text();
  const set = answer.headers.getSetCookie().find((value) => /session=./.test(value))?.split(';')[0];
  return { status: answer.status, json: text ? JSON.parse(text) : null, cookie: set };
}

async function connect(browser, profile) {
  const child = spawn(browser, ['--headless=new', '--disable-gpu', '--remote-debugging-port=0', '--no-first-run', `--user-data-dir=${profile}`, 'about:blank'], { stdio: 'ignore' });
  const portFile = join(profile, 'DevToolsActivePort');
  for (let waited = 0; !existsSync(portFile) && waited < 20000; waited += 100) await sleep(100);
  const [port, path] = readFileSync(portFile, 'utf8').split('\n');
  const socket = new WebSocket(`ws://127.0.0.1:${port}${path}`);
  await new Promise((done, broken) => { socket.onopen = done; socket.onerror = broken; });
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
    new Promise((done, broken) => { open.set(++next, { done, broken }); socket.send(JSON.stringify({ id: next, method, params, sessionId })); });
  return { send, stop: () => send('Browser.close').catch(() => child.kill()) };
}

async function tab(cdp, existing) {
  const targetId = existing ?? (await cdp.send('Target.createTarget', { url: 'about:blank' })).targetId;
  const { sessionId } = await cdp.send('Target.attachToTarget', { targetId, flatten: true });
  const send = (method, params) => cdp.send(method, params, sessionId);
  await send('Page.enable');
  await send('Network.enable');
  const { userAgent } = await cdp.send('Browser.getVersion');
  await send('Network.setUserAgentOverride', { userAgent: userAgent.replace('Headless', ''), acceptLanguage: 'en-US' });
  await send('Emulation.setDeviceMetricsOverride', { width: 800, height: 520, deviceScaleFactor: 1, mobile: false });
  const read = async (expression) => (await send('Runtime.evaluate', { expression, returnByValue: true, awaitPromise: true })).result.value;
  const until = async (expression, what) => {
    for (let waited = 0; waited < 20000; waited += 100) {
      if (await read(expression).catch(() => false)) return;
      await sleep(100);
    }
    throw new Error(`timed out: ${what}; page: ${await read(`location.origin + location.pathname + ' | ' + document.body.innerText`).catch(() => '(gone)')}`);
  };
  const click = async (id) => {
    await until(`!!document.querySelector('#${id}:not([disabled])')`, `button #${id}`);
    // A user gesture, so that a link into a tab of its own is not taken for a pop-up.
    await send('Runtime.evaluate', { expression: `document.querySelector('#${id}').click()`, userGesture: true });
  };
  return {
    read, until, click,
    go: (url) => send('Page.navigate', { url }),
    text: (wanted) => until(`document.body.innerText.includes(${JSON.stringify(wanted)})`, `text "${wanted}"`),
    address: () => read('location.pathname + location.search + location.hash'),
    back: async () => {
      const { currentIndex, entries } = await send('Page.getNavigationHistory');
      await send('Page.navigateToHistoryEntry', { entryId: entries[currentIndex - 1].id });
      await sleep(600);
    },
    shot: async (name) => writeFileSync(join(OUT, `${name}.png`), Buffer.from((await send('Page.captureScreenshot', { format: 'png' })).data, 'base64')),
    dropCookies: async (match) => {
      const { cookies } = await send('Network.getAllCookies');
      for (const cookie of cookies.filter((c) => c.name.includes(match))) await send('Network.deleteCookies', { name: cookie.name, domain: cookie.domain, path: cookie.path });
    },
  };
}

const processes = [];
// The emergency link is written into a page; its folder must belong to this account alone.
const LINKS = mkdtempSync(join(tmpdir(), 'kc-walk-'));
const results = [];
let cdp;
const servers = [];
try {
  rmSync(OUT, { recursive: true, force: true });
  mkdirSync(OUT, { recursive: true });
  const [houseBack, appBack] = [await freePort(), await freePort()];
  servers.push(proxy(houseBack, 'house'), proxy(appBack, 'app'));
  const HOUSE = `http://127.0.0.1:${await listen(servers[0])}`;
  const APP = `http://127.0.0.1:${await listen(servers[1])}`;
  const houseEnv = { ...environment('Source', DB_HOUSE, `${HOUSE}/`, '', houseBack), Demo__SignIn__FreshProof: 'true' };
  const appEnv = { ...environment('Linked', DB_APP, `${HOUSE}/`, APP, appBack), Demo__SignIn__EmergencyLinkFile: join(LINKS, 'emergency.html') };
  for (const env of [houseEnv, appEnv]) processes.push(spawn('dotnet', [DLL], { cwd: BIN, env, stdio: ['ignore', 'pipe', 'pipe'] }));
  const log = [];
  for (const [index, child] of processes.entries()) for (const stream of [child.stdout, child.stderr]) stream.on('data', (d) => log.push(`${index}: ${d}`));
  for (const origin of [HOUSE, APP]) {
    let up = false;
    for (let i = 0; i < 120 && !up; i++) up = await fetch(`${origin}/api/session`).then((r) => r.ok, () => false) || (await sleep(500), false);
    if (!up) throw new Error(`${origin} did not start: ${log.join('').slice(-1500)}`);
  }

  const step = () => Math.floor(Date.now() / 30000);
  const setup = await call(HOUSE, 'POST', '/session/setup', { password: PASSWORD });
  if (setup.status >= 300) throw new Error(`house setup ${setup.status} ${JSON.stringify(setup.json)}`);
  const enrolment = await call(HOUSE, 'POST', '/session/totp/enrolment', {}, setup.cookie, { password: PASSWORD });
  if (!enrolment.json?.secret) throw new Error(`enrolment ${enrolment.status} ${JSON.stringify(enrolment.json)}`);
  let used = step();
  const enabled = await call(HOUSE, 'POST', '/session/totp', { code: totp(enrolment.json.secret, used) }, setup.cookie, { password: PASSWORD });
  if (enabled.status >= 300) throw new Error(`totp ${enabled.status} ${JSON.stringify(enabled.json)}`);
  const recovery = enabled.json.recoveryCodes;
  setup.cookie = enabled.cookie ?? setup.cookie;
  // A code works once: every proof takes the next one.
  const nextCode = async () => {
    while (step() <= used) await sleep(1000);
    used = step();
    return totp(enrolment.json.secret, used);
  };
  const appSetup = await call(APP, 'POST', '/session/setup', { password: PASSWORD });
  if (appSetup.status >= 300) throw new Error(`app setup ${appSetup.status}`);

  const offer = spawn('dotnet', [DLL, '--pair-offer', 'Sign-in demo linked app', '--return-origin', APP], { cwd: BIN, env: houseEnv });
  const link = spawn('dotnet', [DLL, '--link-to-house'], { cwd: BIN, env: appEnv });
  offer.stdout.on('data', (d) => (String(d).startsWith('info') || String(d).startsWith('warn') ? null : link.stdin.write(d)));
  let said = '';
  offer.stderr.on('data', (d) => (said += d));
  link.stderr.on('data', (d) => (said += d));
  offer.on('close', () => link.stdin.end());
  const code = await new Promise((done) => link.on('close', done));
  if (code !== 0) throw new Error(`pairing exit ${code}: ${said.slice(0, 600)}`);
  results.push('ok   paired on the command line, house and app in their own throwaway databases');

  const clients = await call(HOUSE, 'GET', '/app-link/clients', undefined, setup.cookie);
  const id = clients.json.clients.find((c) => c.state === 'Active').id;
  const granted = await call(HOUSE, 'PUT', `/app-link/clients/${id}/sign-in`, {}, setup.cookie, { password: PASSWORD, code: await nextCode() });
  if (granted.status !== 204) throw new Error(`grant ${granted.status} ${JSON.stringify(granted.json)}`);
  psql(DB_APP, 'update owner_account set sign_in_at_house = true');

  cdp = await connect(findBrowser(failFor('real-walk')), join(OUT, '.browser-profile'));
  const page = await tab(cdp);
  const main = page;
  const atHouse = async (how, emergencyCode = 0, page = main) => {
    await page.dropCookies('source_owner');
    await page.go(`${HOUSE}/`);
    await page.until(`document.readyState === 'complete' && !!document.body`, 'house loaded');
    const body = how === 'code' ? { password: PASSWORD, code: await nextCode() } : { password: PASSWORD, recoveryCode: recovery[emergencyCode] };
    const status = await page.read(`fetch('/api/session/login', { method: 'POST', headers: { 'Content-Type': 'application/json', 'X-Kc-Demo-Request': '1' }, body: ${JSON.stringify(JSON.stringify(body))} }).then(async (r) => r.status === 204 ? 204 : r.status + " " + (await r.text()))`);
    if (status !== 204) throw new Error(`house sign-in ${status}`);
  };
  const appState = () => page.read(`fetch('/api/session').then((r) => r.json()).then((s) => s.state + (s.signedInVia ? ' via ' + s.signedInVia : '') + (s.recoveryRestricted ? ' restricted' : ''))`);
  const freshApp = async () => {
    await page.dropCookies('linked');
    await page.dropCookies('kc_signin');
    await page.go(`${APP}/`);
    await page.until(`location.origin === '${APP}' && !!document.querySelector('#kc-house-sign-in:not([disabled])')`, 'sign-in card with a ready button');
  };
  const toHouse = async () => {
    await page.click('kc-house-sign-in');
    await page.until(`location.origin === '${HOUSE}' && !!document.querySelector('#demo-house-allow')`, 'house page with the request');
  };
  const scenario = async (name, body) => {
    Object.assign(switches, { houseDown: false, doubleFinish: false });
    seen.length = 0;
    try {
      results.push(`ok   ${name}: ${await body()}`);
    } catch (error) {
      results.push(`FAIL ${name}: ${error.message.slice(0, 500)}`);
    }
    results.push(`     calls: ${seen.join('; ')}`);
  };

  await atHouse('code');
  await scenario('sign in', async () => {
    await freshApp();
    await page.shot('r1-card');
    await toHouse();
    const address = await page.address();
    await page.click('demo-house-allow');
    await page.until(`location.origin === '${APP}' && !!document.querySelector('#demo-sign-out')`, 'signed in');
    await page.shot('r2-signed-in');
    return `house address ${address}; app ${await appState()} at ${await page.address()}`;
  });
  await scenario('finish twice', async () => {
    await freshApp();
    await toHouse();
    switches.doubleFinish = true;
    await page.click('demo-house-allow');
    await page.until(`location.origin === '${APP}' && (!!document.querySelector('#demo-sign-out') || !!document.querySelector('#kc-house-back'))`, 'an outcome');
    return `app ${await appState()}`;
  });
  await scenario('cancel: Back on the house page', async () => {
    await freshApp();
    await toHouse();
    await page.back();
    await page.until(`location.origin === '${APP}' && !!document.querySelector('#kc-house-sign-in:not([disabled])')`, 'card again');
    return `card usable again, app ${await appState()}`;
  });
  await scenario('house unreachable at the start', async () => {
    await freshApp();
    switches.houseDown = true;
    await page.click('kc-house-sign-in');
    await page.text('cannot be reached');
    await page.shot('r4-unreachable-start');
    return 'the card says so and stays';
  });
  await scenario('house unreachable at finish, then try again', async () => {
    await freshApp();
    await toHouse();
    switches.houseDown = true;
    await page.click('demo-house-allow');
    await page.until(`location.origin === '${APP}' && !!document.querySelector('#kc-house-back')`, 'the return page with an outcome');
    await page.shot('r5-unreachable-finish');
    const first = await page.read('document.body.innerText');
    switches.houseDown = false;
    const retry = await page.read(`!!document.querySelector('#kc-house-retry')`);
    if (retry) {
      await page.click('kc-house-retry');
      await page.until(`!!document.querySelector('#demo-sign-out') || !document.querySelector('#kc-house-retry')`, 'outcome of the retry');
      await sleep(1000);
    }
    return `first: "${first.replace(/\n+/g, ' / ')}"; retry button ${retry}; then app ${await appState()}, page "${(await page.read('document.body.innerText')).slice(0, 80).replace(/\n+/g, ' / ')}"`;
  });
  const signInToSensitiveStep = async () => {
    await freshApp();
    await toHouse();
    await page.click('demo-house-allow');
    await page.until(`location.origin === '${APP}' && !!document.querySelector('#demo-sign-out')`, 'signed in');
    await page.go(`${APP}/sensitive`);
    await page.click('demo-sensitive');
    await page.until(`!!document.querySelector('#kc-house-proof-link')`, 'the step stays closed without a proof');
    if ((await page.read(`document.querySelector('#demo-sensitive-result').textContent`)).includes('Done')) throw new Error('done without a proof');
    if (await page.read(`!!document.querySelector('#kc-step-up-password')`)) throw new Error('the app asks for a password');
  };
  const newTab = async () => {
    const before = new Set((await cdp.send('Target.getTargets')).targetInfos.map((target) => target.targetId));
    await page.click('kc-house-proof-link');
    for (let waited = 0; waited < 20000; waited += 100) {
      const found = (await cdp.send('Target.getTargets')).targetInfos.find((target) => target.type === 'page' && !before.has(target.targetId));
      if (found) return { id: found.targetId, ...(await tab(cdp, found.targetId)) };
      await sleep(100);
    }
    throw new Error('the link opened no tab');
  };
  const type = (in_, id, value) =>
    in_.read(`(() => { const field = document.querySelector('#${id}'); field.value = ${JSON.stringify('')} + ${JSON.stringify(value)}; field.dispatchEvent(new Event('input')); })()`);
  await scenario('a sensitive step: closed without a proof, open with it', async () => {
    await signInToSensitiveStep();
    await page.shot('r8-proof-wanted');
    const second = await newTab();
    await second.until(`location.origin === '${HOUSE}' && !!document.querySelector('#demo-house-allow')`, 'the house asks in the new tab');
    await second.click('demo-house-allow');
    await second.until(`!!document.querySelector('#kc-own-proof-password')`, 'the proof dialog');
    await type(second, 'kc-own-proof-password', PASSWORD);
    await second.until(`!!document.querySelector('#kc-own-proof-code')`, 'the code field');
    await type(second, 'kc-own-proof-code', await nextCode());
    await second.click('kc-own-proof-submit');
    await page.until(`document.querySelector('#demo-sensitive-result')?.textContent.includes('Done')`, 'the step repeated by itself');
    await page.shot('r9-proof-given');
    switches.houseDown = true;
    await page.click('demo-sensitive');
    await page.text('cannot be reached');
    await page.shot('r11-step-house-unreachable');
    switches.houseDown = false;
    await page.click('demo-sensitive');
    await page.until(`document.querySelector('#demo-sensitive-result')?.textContent.includes('Done')`, 'done once the house answers');
    const houseTab = await tab(cdp);
    await atHouse('code', 0, houseTab);
    await houseTab.read(`fetch('/api/demo/sign-in/sign-out-everywhere', { method: 'POST', headers: { 'X-Kc-Demo-Request': '1' } }).then((r) => r.status)`);
    await page.click('demo-sensitive');
    await page.until(`!!document.querySelector('#kc-house-sign-in')`, 'signed out at the house leads to the sign-in');
    await atHouse('code', 0, houseTab);
    await sleep(500);
    const open = (await cdp.send('Target.getTargets')).targetInfos.some((target) => target.targetId === second.id);
    return `closed first, done after the proof; house away: says so and works again; signed out at the house: the sign-in; the second tab ${open ? 'stayed open' : 'closed itself'}`;
  });
  await scenario('a proof refused: That was not me', async () => {
    await signInToSensitiveStep();
    const second = await newTab();
    await second.until(`location.origin === '${HOUSE}' && !!document.querySelector('#demo-house-refuse')`, 'the house asks in the new tab');
    await second.click('demo-house-refuse');
    await second.until(`location.origin === '${APP}' && !!document.querySelector('#kc-house-back')`, 'back at the app');
    await page.click('demo-sensitive');
    await page.until(`!!document.querySelector('#kc-house-proof-link')`, 'still closed');
    return `the tab says "${(await second.read(`document.querySelector('[role=status]').textContent`)).trim()}", the step stays closed`;
  });
  await scenario('an AI card: a model on the internet becomes the default only after the proof', async () => {
    const prove = async () => {
      const second = await newTab();
      await second.until(`location.origin === '${HOUSE}' && !!document.querySelector('#demo-house-allow')`, 'the house asks in the new tab');
      await second.click('demo-house-allow');
      await second.until(`!!document.querySelector('#kc-own-proof-password')`, 'the proof dialog');
      await type(second, 'kc-own-proof-password', PASSWORD);
      await second.until(`!!document.querySelector('#kc-own-proof-code')`, 'the code field');
      await type(second, 'kc-own-proof-code', await nextCode());
      await second.click('kc-own-proof-submit');
    };
    const send = (path, body) =>
      page.read(`fetch('${path}', { method: 'POST', headers: { 'Content-Type': 'application/json', 'X-Kc-Demo-Request': '1' }, body: ${JSON.stringify(JSON.stringify(body))} }).then(async (r) => r.status === 204 ? 204 : r.status + " " + (await r.text()))`);
    // A linked app takes providers with a key from the house, so the seed is one without a key. Adding it needs a proof itself: it is given once for the seed, then the app signs in anew without one.
    await signInToSensitiveStep();
    await prove();
    await page.until(`document.querySelector('#demo-sensitive-result')?.textContent.includes('Done')`, 'proven');
    const provider = { providerId: 'walk', providerName: 'Walk AI', apiKey: '', requiresApiKey: false, baseUrl: 'https://api.example.org/v1/', apiVersion: null, isEnabled: true, priority: 10 };
    const added = [await send('/api/llm/providers', provider), await send('/api/llm/models', { modelId: 'walk-model', modelName: 'Walk model', apiModelId: 'walk-model', providerId: 'walk' })];
    if (added.some((status) => status !== 204)) throw new Error(`seed ${added}`);
    await freshApp();
    await toHouse();
    await page.click('demo-house-allow');
    await page.until(`location.origin === '${APP}' && !!document.querySelector('#demo-sign-out')`, 'signed in');
    const star = `document.querySelector('.model-row .make-default-button:not([disabled])')`;
    const isDefault = `!!document.querySelector('.model-row .default-mark')`;
    const step = `!!document.querySelector('kc-step-up-again #kc-house-proof-link')`;
    await page.until(`!!${star}`, 'the model with its star');
    await page.read(`${star}.click()`);
    await page.until(step, 'the step in the card');
    await page.click('kc-step-up-cancel');
    await page.until(`!document.querySelector('kc-step-up-again') && !(${isDefault})`, 'cancel leaves the model as it was');
    await page.read(`${star}.click()`);
    await page.until(step, 'the step again');
    await prove();
    await page.until(`${isDefault} && !document.querySelector('kc-step-up-again')`, 'the same choice sent after the proof');
    return 'the star asks, Cancel changes nothing, after the proof the model is the default by itself';
  });
  await scenario('emergency link', async () => {
    const made = spawnSync('dotnet', [DLL, '--emergency-link', '--to-file'], { cwd: BIN, env: appEnv, encoding: 'utf8', timeout: 30000 });
    if (made.status !== 0) throw new Error(`command exit ${made.status}: ${made.stderr.slice(0, 300)}`);
    const link = /https?:[^"'<>\s]+#once=[A-Za-z0-9_-]+/.exec(readFileSync(join(LINKS, 'emergency.html'), 'utf8'))?.[0];
    if (!link) throw new Error('no link in the page');
    await page.dropCookies('linked');
    await page.go(link);
    await page.until(`!!document.querySelector('#kc-house-open')`, 'the question before the use');
    const address = await page.address();
    await page.shot('r6-emergency-link');
    if ((await appState()) !== 'SignedOut') throw new Error('used before the click');
    await page.click('kc-house-open');
    await page.until(`!!document.querySelector('#demo-sign-out')`, 'signed in');
    const state = await appState();
    await page.dropCookies('linked');
    await page.go('about:blank');
    await page.go(link);
    await page.click('kc-house-open');
    await page.text('no longer valid');
    return `address before the click ${address}; app ${state}; the same link again: no longer valid`;
  });
  await atHouse('recovery');
  await scenario('emergency code at the house', async () => {
    await freshApp();
    await toHouse();
    await page.click('demo-house-allow');
    await page.until(`location.origin === '${APP}' && (!!document.querySelector('#demo-sign-out') || !!document.querySelector('#kc-house-back'))`, 'an outcome');
    await page.shot('r7-emergency-code');
    return `app ${await appState()}; page "${(await page.read('document.body.innerText')).slice(0, 200).replace(/\n+/g, ' / ')}"`;
  });
  await atHouse('code');
  await scenario('a proof with an emergency sign-in at the house', async () => {
    await signInToSensitiveStep();
    await atHouse('recovery', 1, await tab(cdp));
    const second = await newTab();
    await second.until(`location.origin === '${HOUSE}' && !!document.querySelector('#demo-house-may-not')`, 'the house says why it may not');
    await second.shot('r10-may-not-allow');
    if (await second.read(`!!document.querySelector('#demo-house-allow')`)) throw new Error('an allow button is shown');
    return `no button to allow, "${await second.read(`document.querySelector('#demo-house-may-not').textContent.trim()`)}"`;
  });
} catch (error) {
  results.push(`FAIL setup: ${error.stack.slice(0, 1500)}`);
} finally {
  await cdp?.stop();
  await sleep(1000);
  rmSync(join(OUT, '.browser-profile'), { recursive: true, force: true, maxRetries: 5 });
  for (const server of servers) { server.close(); server.closeAllConnections(); }
  for (const child of processes) child.kill();
  rmSync(LINKS, { recursive: true, force: true });
  await sleep(1500);
  for (const database of [DB_HOUSE, DB_APP]) {
    try { psql('postgres', `drop database if exists ${database} with (force)`); results.push(`dropped ${database}`); } catch (error) { results.push(`NOT dropped ${database}: ${error.message}`); }
  }
  console.log(results.join('\n'));
  console.log(`house-way-real-walk: the pictures are in ${OUT}`);
  process.exit(results.some((line) => line.startsWith('FAIL')) ? 1 : 0);
}
