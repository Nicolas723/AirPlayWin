// CDP test harness for the phone web app.
//  - startMock(): a fake AirPlayWin server (Node http) that serves the real files from
//    src/AirPlayWin/FileShare/web/ at / and /app/*, plus /sw.js and a few fake API endpoints.
//  - launchBrowser(): Edge headless driven over the Chrome DevTools Protocol (global WebSocket).
//  - withCleanup(): overall timeout + guaranteed cleanup (Edge process tree, servers) even on failure.
import http from 'node:http';
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import zlib from 'node:zlib';
import { spawn, execFileSync } from 'node:child_process';
import { fileURLToPath } from 'node:url';

const HERE = path.dirname(fileURLToPath(import.meta.url));
export const FILESHARE_DIR = path.resolve(HERE, '../../../src/AirPlayWin/FileShare');
export const WEB_DIR = path.join(FILESHARE_DIR, 'web');
export const EDGE = 'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe';
export const TOKEN = 'tok';

const TYPES = {
  '.html': 'text/html; charset=utf-8',
  '.css': 'text/css; charset=utf-8',
  '.js': 'text/javascript; charset=utf-8',
  '.svg': 'image/svg+xml',
  '.png': 'image/png',
  '.json': 'application/json; charset=utf-8',
};

// QuickActions.MaxIconLength on the PC
export const ICON_MAX = 32;

// Same as FileShareServer.WithAssetVersion: the page's links to its /app/ files get ?v=<version>.
export const withAssetVersion = (html, version) =>
  html.replace(/((?:src|href)=")(\/app\/[^"?#]+)"/g, (_, a, b) => `${a}${b}?v=${encodeURIComponent(version)}"`);

export const sleep = ms => new Promise(r => setTimeout(r, ms));

/**
 * Fake AirPlayWin server.
 * opts: { name, id = 'pc1', bind = '127.0.0.1', urlHost = bind, port = 0, infoHost = bind, infoPort = <own port>,
 *         remote: object for /api/remote (or a function returning it),
 *         control: value of /api/info.control (default true),
 *         quick: in-memory /api/quick state (default all off, clip ready) or 404 to act like an older PC
 *           without /api/quick; every POST /api/quick id is recorded in quickPosts,
 *         clipKeysFail: true -> POST clip answers ok:false 'keys-failed' (Win+Alt+G couldn't be pressed),
 *         captures: body for /api/captures (default 2 items; 403 when control is off),
 *         media / audio: bodies for /api/media and /api/audio (404 when unset),
 *         version: app version (default '9.9.9'): /api/info and the ?v= added to the page's /app/ links, like the PC,
 *         sw: source served as /sw.js (default: the real file, read on every request),
 *         delay: (path) => ms to hold the next page/file response for that path (one-shot; default none),
 *         actionIcons: { [actionId]: Buffer } PNGs for /api/actions/<id>/icon (any other id: 404, like an action
 *           without a Windows icon or an older PC); every request is recorded in iconRequests,
 *         infoFail: number of next /api/info requests left unanswered (the page's request times out) }
 * Returns { port, url, opts, setDown(bool), stop(), start(), close() }.
 * "down" mode: every /api/* request hangs (the PC is unreachable but the page still loads).
 */
export async function startMock(opts) {
  const o = { id: 'pc1', bind: '127.0.0.1', port: 0, control: true, quickPosts: [], iconRequests: [], infoFail: 0, version: '9.9.9', ...opts };
  if (o.quick === undefined) o.quick = { soundMuted: false, micAvailable: true, micMuted: false, awake: false, clip: 'ready' };
  let down = false;
  const sockets = new Set();
  let port = o.port;

  const send = (res, status, body, type) => {
    res.writeHead(status, {
      'Content-Type': type || 'application/json; charset=utf-8',
      'Cache-Control': 'no-store',
    });
    res.end(typeof body === 'string' || Buffer.isBuffer(body) ? body : JSON.stringify(body));
  };
  const sendFile = (res, file) => {
    const type = TYPES[path.extname(file).toLowerCase()];
    if (!type || !fs.existsSync(file) || !fs.statSync(file).isFile()) return send(res, 404, { error: 'not found' });
    send(res, 200, fs.readFileSync(file), type);
  };

  const handler = (req, res) => {
    const u = new URL(req.url, `http://${req.headers.host}`);
    const p = u.pathname;
    if (p.startsWith('/api/')) {
      res.setHeader('Access-Control-Allow-Origin', '*');
      res.setHeader('Access-Control-Allow-Headers', 'X-Token, X-File-Name, Content-Type');
      res.setHeader('Access-Control-Allow-Methods', 'GET, POST, PUT, OPTIONS');
      if (req.method === 'OPTIONS') { res.writeHead(204); return res.end(); }
      if (down) return;   // hang: the request stays open until the client gives up or the server stops
    }

    const wait = o.delay?.(p) || 0;
    if (wait && !p.startsWith('/api/')) { setTimeout(() => { o.delay = null; handler(req, res); }, wait); return; }
    if (p === '/') return send(res, 200, withAssetVersion(fs.readFileSync(path.join(WEB_DIR, 'index.html'), 'utf8'), o.version), TYPES['.html']);
    if (p.startsWith('/app/')) {
      const rel = decodeURIComponent(p.slice('/app/'.length));
      if (!rel || rel.includes('..') || rel.includes('\\')) return send(res, 404, { error: 'not found' });
      return sendFile(res, path.join(WEB_DIR, rel));
    }
    if (p === '/sw.js') return o.sw != null ? send(res, 200, o.sw, TYPES['.js']) : sendFile(res, path.join(FILESHARE_DIR, 'sw.js'));
    if (p === '/icon-180.png' || p === '/icon-512.png') return sendFile(res, path.join(FILESHARE_DIR, p.slice(1)));
    if (p === '/manifest.webmanifest')
      return send(res, 200, { name: 'AirPlayWin', short_name: 'AirPlayWin', start_url: '/', scope: '/', display: 'standalone' },
        'application/manifest+json');

    if (p === '/api/info' && o.infoFail > 0) { o.infoFail--; return; }   // hangs: the page's request times out
    if (p === '/api/info')
      return send(res, 200, { id: o.id, name: o.name, host: o.infoHost ?? o.bind, port: o.infoPort ?? port, version: o.version, control: o.control !== false });
    if (p === '/api/pair') return send(res, 403, { error: 'invalid' });

    const token = req.headers['x-token'] || u.searchParams.get('t');
    if (token !== TOKEN) return send(res, 401, { error: 'unauthorized' });

    if (p === '/api/peers') return send(res, 200, [{ id: o.id, name: o.name, url: `http://${o.bind}:${port}`, self: true }]);
    if (p === '/api/actions' && req.method === 'PUT') {
      let body = '';
      req.on('data', c => { body += c; });
      // like QuickActions.Clean on the PC: the icon is trimmed and cut to MaxIconLength
      req.on('end', () => { o.actions = JSON.parse(body || '[]').map(a => ({ ...a, icon: String(a.icon ?? '').trim().slice(0, ICON_MAX) })); o.actionsPuts = (o.actionsPuts || 0) + 1; send(res, 200, o.actions); });
      return;
    }
    if (p === '/api/actions') return send(res, 200, o.actions || []);
    const iconMatch = /^\/api\/actions\/([^/]+)\/icon$/.exec(p);
    if (iconMatch) {
      const id = decodeURIComponent(iconMatch[1]);
      o.iconRequests.push({ id, v: u.searchParams.get('v') });
      const png = o.actionIcons?.[id];
      return png ? send(res, 200, png, 'image/png') : send(res, 404, { error: 'no icon' });
    }
    if (p === '/api/actions/apps') return send(res, 200, [{ name: 'Bloc de notas', path: 'C:/ProgramData/Microsoft/Windows/Start Menu/Programs/Bloc de notas.lnk' }]);
    if (p === '/api/files') return send(res, 200, []);
    if (p === '/api/captures') {
      if (o.control === false) return send(res, 403, { error: 'disabled' });
      return send(res, 200, o.captures || [
        { name: 'Captura 2026-12-13 10.30.00.png', path: 'C:\\Users\\me\\Videos\\Captures\\Captura 2026-12-13 10.30.00.png', size: 2400000, modified: '2026-12-13T10:30:00Z', video: false },
        { name: 'Clip 2026-12-13 10.38.00.mp4', path: 'C:\\Users\\me\\Videos\\Captures\\Clip 2026-12-13 10.38.00.mp4', size: 31457280, modified: '2026-12-13T10:38:00Z', video: true },
      ]);
    }
    if (p === '/api/tasks' || p === '/api/windows') return send(res, 200, []);
    if (p === '/api/media' && o.media) return send(res, 200, o.media);
    if (p === '/api/audio' && o.audio) return send(res, 200, o.audio);
    if (p === '/api/quick') {
      if (o.quick === 404) return send(res, 404, { error: 'not found' });
      if (o.control === false) return send(res, 403, { error: 'disabled' });
      if (req.method !== 'POST') return send(res, 200, o.quick);
      let body = '';
      req.on('data', c => { body += c; });
      req.on('end', () => {
        const { id } = JSON.parse(body || '{}');
        o.quickPosts.push(id);
        const q = o.quick;
        let ok = true, message = null;
        if (id === 'sound') q.soundMuted = !q.soundMuted;
        else if (id === 'mic') { if (q.micAvailable) q.micMuted = !q.micMuted; else { ok = false; message = 'no-mic'; } }
        else if (id === 'awake') q.awake = !q.awake;
        else if (id === 'clip') { if (q.clip !== 'ready') { ok = false; message = 'needs-setup'; } else if (o.clipKeysFail) { ok = false; message = 'keys-failed'; } }
        else if (id === 'screenshot') message = 'Captura 2026-12-13 10.00.00.png';
        else if (id !== 'lock' && id !== 'clip-settings') return send(res, 400, { error: 'bad id' });
        send(res, 200, { ok, message, state: q });
      });
      return;
    }
    if (p === '/api/remote') {
      const r = typeof o.remote === 'function' ? o.remote() : o.remote;
      return send(res, 200, r || { installed: false, running: false, https: false, url: null });
    }
    return send(res, 404, { error: 'not found' });
  };

  let server = null;
  const start = () => new Promise((resolve, reject) => {
    server = http.createServer(handler);
    server.on('connection', s => { sockets.add(s); s.on('close', () => sockets.delete(s)); });
    server.once('error', reject);
    server.listen(port, o.bind, () => { port = server.address().port; resolve(); });
  });
  const stop = () => new Promise(resolve => {
    if (!server) return resolve();
    const s = server; server = null;
    for (const sock of sockets) sock.destroy();
    sockets.clear();
    s.close(() => resolve());
  });

  await start();
  const host = o.urlHost || o.bind;   // e.g. 'localhost' (a secure context, so the service worker runs)
  return {
    get port() { return port; },
    get url() { return `http://${host}:${port}`; },
    opts: o,
    setDown(v) { down = !!v; },
    start,
    stop,
    close: stop,
  };
}

// Kill only the process tree we started.
function killTree(pid) {
  if (!pid) return;
  try { execFileSync('taskkill', ['/PID', String(pid), '/T', '/F'], { stdio: 'ignore' }); } catch {}
}
const liveBrowsers = new Set();
process.on('exit', () => { for (const pid of liveBrowsers) killTree(pid); });

/**
 * Launches Edge headless with a temporary profile and connects to its page target.
 * Returns { navigate(url), evaluate(expr), waitFor(expr, ms), screenshot(file), sleep, errors, close() }.
 */
export async function launchBrowser({ width = 390, height = 844 } = {}) {
  const profile = fs.mkdtempSync(path.join(os.tmpdir(), 'apw-cdp-'));
  const proc = spawn(EDGE, [
    '--headless=new', '--disable-gpu', '--remote-debugging-port=0', `--user-data-dir=${profile}`,
    '--no-first-run', '--no-default-browser-check', '--disable-extensions', '--disable-sync',
    `--window-size=${width},${height}`, 'about:blank',
  ], { stdio: 'ignore' });
  liveBrowsers.add(proc.pid);

  let ws = null, closed = false;
  const close = async () => {
    if (closed) return;
    closed = true;
    try { ws?.close(); } catch {}
    killTree(proc.pid);
    liveBrowsers.delete(proc.pid);
    for (let i = 0; i < 20; i++) {   // Edge may hold the profile for a moment after exiting
      try { fs.rmSync(profile, { recursive: true, force: true }); break; } catch { await sleep(250); }
    }
  };

  try {
    // DevToolsActivePort: first line = port chosen by --remote-debugging-port=0
    const portFile = path.join(profile, 'DevToolsActivePort');
    let devPort = null;
    for (let i = 0; i < 80 && !devPort; i++) {
      if (fs.existsSync(portFile)) devPort = Number(fs.readFileSync(portFile, 'utf8').split('\n')[0]) || null;
      if (!devPort) await sleep(250);
    }
    if (!devPort) throw new Error('Edge did not open its DevTools port');
    let target = null;
    for (let i = 0; i < 40 && !target; i++) {
      try {
        const list = await (await fetch(`http://127.0.0.1:${devPort}/json/list`)).json();
        target = list.find(t => t.type === 'page');
      } catch {}
      if (!target) await sleep(250);
    }
    if (!target) throw new Error('no page target');

    ws = new WebSocket(target.webSocketDebuggerUrl);
    await new Promise((resolve, reject) => { ws.onopen = resolve; ws.onerror = () => reject(new Error('CDP connect failed')); });
    let nextId = 1;
    const pending = new Map();
    const listeners = new Set();
    const errors = [];
    ws.onmessage = ev => {
      const m = JSON.parse(ev.data);
      if (m.id && pending.has(m.id)) {
        const { resolve, reject } = pending.get(m.id); pending.delete(m.id);
        if (m.error) reject(new Error(m.error.message)); else resolve(m.result);
      } else if (m.method) {
        if (m.method === 'Runtime.exceptionThrown') {
          const d = m.params.exceptionDetails;
          errors.push(`${d.exception?.description || d.text} (${d.url || ''}:${d.lineNumber})`);
        }
        for (const l of listeners) l(m);
      }
    };
    ws.onclose = () => { for (const { reject } of pending.values()) reject(new Error('CDP closed')); pending.clear(); };
    const send = (method, params = {}) => {
      if (closed) return Promise.reject(new Error('browser closed'));
      const id = nextId++;
      return new Promise((resolve, reject) => { pending.set(id, { resolve, reject }); ws.send(JSON.stringify({ id, method, params })); });
    };
    await send('Page.enable');
    await send('Runtime.enable');

    const navigate = async url => {
      let onLoad;
      const loaded = new Promise(r => { onLoad = m => { if (m.method === 'Page.loadEventFired') r(); }; listeners.add(onLoad); });
      try {
        await send('Page.navigate', { url });
        await Promise.race([loaded, sleep(10000)]);
      } finally { listeners.delete(onLoad); }
    };
    const evaluate = async expr => {
      const r = await send('Runtime.evaluate', { expression: expr, returnByValue: true, awaitPromise: true });
      if (r.exceptionDetails) throw new Error(r.exceptionDetails.exception?.description || r.exceptionDetails.text);
      return r.result.value;
    };
    // polls a boolean expression; returns true as soon as it holds, false after ms
    const waitFor = async (expr, ms) => {
      const end = Date.now() + ms;
      while (Date.now() < end) {
        if (closed) throw new Error('browser closed');
        try { if (await evaluate(expr)) return true; } catch (e) { if (closed) throw e; }
        await sleep(250);
      }
      return false;
    };
    const screenshot = async file => {
      const r = await send('Page.captureScreenshot', { format: 'png' });
      fs.writeFileSync(file, Buffer.from(r.data, 'base64'));
      return r.data;
    };
    return { navigate, evaluate, waitFor, screenshot, sleep, errors, send, close };
  } catch (e) {
    await close();
    throw e;
  }
}

/**
 * Runs body(track) with an overall timeout; everything passed to track() (anything with close())
 * is closed afterwards, in reverse order, whether the body passed, threw or timed out.
 */
export async function withCleanup(ms, body) {
  const resources = [];
  const track = r => { resources.push(r); return r; };
  let timer;
  try {
    return await Promise.race([
      body(track),
      new Promise((_, reject) => { timer = setTimeout(() => reject(new Error(`timed out after ${ms} ms`)), ms); }),
    ]);
  } finally {
    clearTimeout(timer);
    for (const r of resources.reverse()) { try { await r.close(); } catch {} }
  }
}

// A size x size PNG filled with one RGBA colour (a stand-in for a Windows program icon).
export function solidPng(size = 32, [r, g, b, a] = [0, 120, 215, 255]) {
  const row = Buffer.alloc(1 + size * 4);
  for (let x = 0; x < size; x++) row.set([r, g, b, a], 1 + x * 4);
  const raw = Buffer.concat(Array.from({ length: size }, () => row));
  const chunk = (type, data) => {
    const len = Buffer.alloc(4); len.writeUInt32BE(data.length);
    const td = Buffer.concat([Buffer.from(type, 'ascii'), data]);
    const crc = Buffer.alloc(4); crc.writeUInt32BE(zlib.crc32(td));
    return Buffer.concat([len, td, crc]);
  };
  const ihdr = Buffer.alloc(13);
  ihdr.writeUInt32BE(size, 0); ihdr.writeUInt32BE(size, 4); ihdr[8] = 8; ihdr[9] = 6;   // 8-bit RGBA
  return Buffer.concat([Buffer.from([0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a]),
    chunk('IHDR', ihdr), chunk('IDAT', zlib.deflateSync(raw)), chunk('IEND', Buffer.alloc(0))]);
}

// small helpers shared by the tests
export const connText = `document.querySelector('#connText')?.textContent || ''`;
export const connectedTo = name => `(${connText}).includes('Conectado a ${name}')`;
