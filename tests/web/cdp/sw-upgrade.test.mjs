// Service worker upgrade: a phone with the old worker (apw-shell-v1, only the page saved) opens the updated app
// once, then the PC can't be reached: the app must still start, entirely from the new worker's copy, with the
// files of the same version as the saved page. Also: with no saved copy, a slow answer (over 4 s) still arrives.
// localhost is a secure context, so the service worker runs there like on the Tailscale HTTPS address.
// Run: node tests/web/cdp/sw-upgrade.test.mjs
import test from 'node:test';
import assert from 'node:assert/strict';
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { startMock, launchBrowser, withCleanup, TOKEN, connectedTo } from './harness.mjs';

const HERE = path.dirname(fileURLToPath(import.meta.url));
// the worker shipped before the app was split into /app/* (git: a1570c3^:src/AirPlayWin/FileShare/sw.js)
const SW_V1 = fs.readFileSync(path.join(HERE, 'fixtures', 'sw-v1.js'), 'utf8');

const cacheNames = `caches.keys()`;
const cachedApp = `(async () => {
  const c = await caches.open('apw-shell-v3');
  return (await c.keys()).map(r => new URL(r.url)).filter(u => u.pathname.startsWith('/app/')).map(u => u.pathname + u.search);
})()`;
const appLinks = `[...document.querySelectorAll('script[src^="/app/"], link[href^="/app/"]')].map(e => e.getAttribute('src') || e.getAttribute('href'))`;

test('v1 -> current worker, then an offline start works from the new copy', { timeout: 150000 }, () =>
  withCleanup(140000, async track => {
    const pc = track(await startMock({ name: 'PC-casa', urlHost: 'localhost', infoHost: 'localhost', version: '1.4.2', sw: SW_V1 }));
    const b = track(await launchBrowser());
    const home = `${pc.url}/?t=${TOKEN}`;

    // the phone as it was: the old worker controls the page and saved only '/'.
    // Headless Edge quirk: until a registration has gone through one update, a paired page left open blocks
    // every later update check of it (the phone's old worker was installed and checked long ago). So the old
    // worker is installed from an unpaired visit and updated once (same code plus a comment) before pairing.
    await b.navigate(`${pc.url}/`);
    assert.ok(await b.waitFor(`!!navigator.serviceWorker.controller`, 9000), 'old worker installed');
    pc.opts.sw = SW_V1 + '\n// installed long ago\n';
    assert.equal(await b.evaluate(`navigator.serviceWorker.getRegistration().then(r => r.update()).then(() => 'ok', e => e.message)`), 'ok');
    for (let i = 0; i < 2; i++) {
      await b.navigate(home);
      assert.ok(await b.waitFor(connectedTo('PC-casa'), 9000), 'connected (old worker)');
      assert.ok(await b.waitFor(`!!navigator.serviceWorker.controller`, 9000), 'old worker controls the page');
    }
    assert.ok(await b.waitFor(`(async () => !!(await (await caches.open('apw-shell-v1')).match('/')))()`, 9000), 'old copy of the page');

    // AirPlayWin updated on the PC: first open after the update (still controlled by the old worker)
    pc.opts.sw = null;
    pc.opts.version = '1.5.0';
    await b.navigate(home);
    assert.ok(await b.waitFor(connectedTo('PC-casa'), 9000), 'connected after the update');
    assert.ok(await b.waitFor(`(async () => { const k = await ${cacheNames}; return k.length === 1 && k[0] === 'apw-shell-v3'; })()`, 15000),
      'old copy replaced by the new one: ' + JSON.stringify(await b.evaluate(cacheNames)));
    const links = await b.evaluate(appLinks);
    assert.ok(links.length > 20 && links.every(l => l.endsWith('?v=1.5.0')), 'page links carry the version: ' + links.slice(0, 3));
    const saved = await b.evaluate(cachedApp);
    assert.deepEqual([...saved].sort(), [...links].sort(), 'every file of the page saved, under its versioned address');
    assert.ok(await b.evaluate(`(async () => (await (await (await caches.open('apw-shell-v3')).match('/')).text()).includes('/app/js/core.js?v=1.5.0'))()`),
      'saved page is the new version');

    // the PC can't be reached: the app still starts, from the copy, without script errors
    await pc.stop();
    b.errors.length = 0;
    await b.navigate(home);
    assert.ok(await b.waitFor(`typeof renderShell === 'function' && typeof boot === 'function'`, 10000), 'scripts ran from the copy');
    assert.ok(await b.waitFor(`document.querySelector('#appNav [data-tab="inicio"]').textContent.includes('Inicio')`, 5000), 'tab bar built');
    assert.ok(await b.evaluate(`[...document.styleSheets].some(s => (s.href || '').includes('/app/app.css') && s.cssRules.length > 0)`), 'styles from the copy');
    assert.deepEqual(b.errors, [], 'no script errors offline');

    // back online, a file with no saved copy that takes longer than 4 s still arrives (no Response.error)
    await pc.start();
    pc.opts.delay = p => (p === '/app/js/pins.js' ? 5500 : 0);
    const status = await b.evaluate(`fetch('/app/js/pins.js?v=other').then(r => r.status, e => 'failed: ' + e.message)`);
    assert.equal(status, 200, 'slow answer delivered');
  }));
