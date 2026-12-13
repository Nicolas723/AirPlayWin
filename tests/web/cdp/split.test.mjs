// The phone web app is split into files served under /app/*; it still connects, and on a secure origin
// (localhost here, the Tailscale HTTPS address in real life) the service worker keeps a copy of the page
// AND its /app/* files, so an offline start still renders and jumps to the other address.
// Run: node tests/web/cdp/split.test.mjs
import test from 'node:test';
import assert from 'node:assert/strict';
import { startMock, launchBrowser, withCleanup, TOKEN, connectedTo } from './harness.mjs';

test('web app split into /app/* files, offline start from the service worker copy', { timeout: 150000 }, () =>
  withCleanup(140000, async track => {
    const lan = track(await startMock({ name: 'PC-casa' }));
    // "remote" on localhost (secure context). It reports itself as host 'localhost' so the page doesn't move
    // to the LAN name, and its /api/remote points at the LAN mock: from here, the other address is the LAN.
    const remote = track(await startMock({ name: 'PC-remoto', urlHost: 'localhost', infoHost: 'localhost' }));
    lan.opts.remote = { installed: true, running: true, https: true, url: remote.url };
    remote.opts.remote = { installed: true, running: true, https: true, url: lan.url };

    for (const [file, type] of [['/app/app.css', 'text/css'], ['/app/js/core.js', 'text/javascript']]) {
      const r = await fetch(remote.url + file);
      assert.equal(r.status, 200, `${file} should be served`);
      assert.match(r.headers.get('content-type') || '', new RegExp(type), `${file} content type`);
    }

    const b = track(await launchBrowser());
    const t0 = Date.now();
    await b.navigate(`${remote.url}/?t=${TOKEN}`);
    const connected = await b.waitFor(connectedTo('PC-remoto'), Math.max(500, 6000 - (Date.now() - t0)));
    assert.ok(connected, `should show "Conectado a PC-remoto" within 6 s (got "${await b.evaluate(`document.querySelector('#connText')?.textContent`)}")`);
    assert.deepEqual(b.errors, [], 'no uncaught script errors');

    // second visit: the service worker (active by now) handles the page and keeps / and /app/*
    assert.ok(await b.waitFor(`(async () => !!(await navigator.serviceWorker.ready).active)()`, 9000), 'service worker active');
    await b.navigate(`${remote.url}/?t=${TOKEN}`);
    assert.ok(await b.waitFor(connectedTo('PC-remoto'), 9000), 'connected on the second visit');
    // the page links its files with the app version (?v=, the mock reports 9.9.9) and they are kept under those addresses
    const cached = `(async () => !!(await caches.match('/')) && !!(await caches.match('/app/app.css?v=9.9.9'))
      && !!(await caches.match('/app/js/core.js?v=9.9.9')))()`;
    assert.ok(await b.waitFor(cached, 9000), 'service worker cache holds / and /app/* (versioned)');
    assert.ok(await b.waitFor(`(JSON.parse(localStorage.getItem('apw.alt') || 'null') || {}).remote === '${lan.url}'`, 9000),
      'the other address is remembered');

    // offline: the server is gone; the page comes from the copy and jumps to the LAN address
    await remote.stop();
    await b.navigate(`${remote.url}/?t=${TOKEN}`);
    assert.ok(await b.waitFor(`location.origin === '${lan.url}' && ${connectedTo('PC-casa')}`, 15000),
      `should end connected on the LAN address (at ${await b.evaluate('location.href').catch(() => '?')})`);
    assert.deepEqual(b.errors, [], 'no uncaught script errors');
  }));
