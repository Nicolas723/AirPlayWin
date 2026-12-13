// One home-screen icon at home and away: automatic fallback between the LAN and the Tailscale address.
// Two mock PCs with the same id: "LAN" on 127.0.0.1 (PC-casa) and "remote" on localhost (PC-remoto;
// localhost is a secure context, so the service worker runs there like on the Tailscale HTTPS address).
// The scenarios run in order in one browser profile: each relies on what the previous ones stored.
// Run: node tests/web/cdp/fallback.test.mjs
import test from 'node:test';
import assert from 'node:assert/strict';
import { startMock, launchBrowser, withCleanup, TOKEN, connectedTo, connText } from './harness.mjs';

test('LAN <-> Tailscale fallback', { timeout: 300000 }, t =>
  withCleanup(290000, async track => {
    const lan = track(await startMock({ name: 'PC-casa' }));
    // reports host 'localhost' so it doesn't move to the LAN name; its /api/remote points at the LAN mock
    // (stands in for the tailnet branch of rememberAddresses, which a localhost origin can't take)
    const remote = track(await startMock({ name: 'PC-remoto', urlHost: 'localhost', infoHost: 'localhost' }));
    lan.opts.remote = { installed: true, running: true, https: true, url: remote.url };
    remote.opts.remote = { installed: true, running: true, https: true, url: lan.url };
    const b = track(await launchBrowser());
    const where = async () => `${await b.evaluate('location.href').catch(() => '?')} "${await b.evaluate(connText).catch(() => '?')}"`;
    const altKnown = url => `(JSON.parse(localStorage.getItem('apw.alt') || 'null') || {}).remote === '${url}'`;
    const noCodeAsked = `document.querySelector('#sheet').hidden && document.querySelector('#needPair').hidden`;

    await t.test('1. home: each address connects (and remembers the other one)', async () => {
      await b.navigate(`${lan.url}/?t=${TOKEN}`);
      assert.ok(await b.waitFor(connectedTo('PC-casa'), 9000), 'LAN connected: ' + await where());
      assert.ok(await b.waitFor(altKnown(remote.url), 9000), 'LAN remembers the remote address');
      for (let i = 0; i < 2; i++) {   // twice: the second visit goes through the service worker and is cached
        await b.navigate(`${remote.url}/?t=${TOKEN}`);
        assert.ok(await b.waitFor(connectedTo('PC-remoto'), 9000), 'remote connected: ' + await where());
        assert.ok(await b.waitFor(`(async () => !!(await navigator.serviceWorker.ready).active)()`, 9000), 'service worker active');
      }
      assert.ok(await b.waitFor(altKnown(lan.url), 9000), 'remote remembers the LAN address');
      assert.ok(await b.waitFor(`(async () => !!(await caches.match('/')))()`, 9000), 'page cached by the service worker');
    });

    await t.test('2. LAN down: opening the LAN address ends on the remote one, no code asked', async () => {
      lan.setDown(true);
      await b.navigate(`${lan.url}/?t=${TOKEN}`);
      assert.ok(await b.waitFor(`location.origin === '${remote.url}' && ${connectedTo('PC-remoto')}`, 14000), await where());
      assert.ok(await b.evaluate(noCodeAsked), 'no pairing code asked');
    });

    await t.test('3. remote server stopped: the remote address loads from the copy and ends on the LAN', async () => {
      lan.setDown(false);
      await remote.stop();
      await b.navigate(`${remote.url}/?t=${TOKEN}`);
      assert.ok(await b.waitFor(`location.origin === '${lan.url}' && ${connectedTo('PC-casa')}`, 14000), await where());
      assert.ok(await b.evaluate(noCodeAsked), 'no pairing code asked');
    });

    await t.test('4. both down: ends on the remote address with fb=1 showing "Sin conexión", no bounce', async () => {
      lan.setDown(true);
      await b.navigate(`${lan.url}/?t=${TOKEN}`);
      const atRemote = `location.origin === '${remote.url}' && new URLSearchParams(location.search).has('fb')`;
      assert.ok(await b.waitFor(`${atRemote} && (${connText}).includes('Sin conexión')`, 16000), await where());
      await b.sleep(7000);   // longer than the 5 s fallback timeout: it must stay put
      assert.ok(await b.evaluate(`${atRemote} && (${connText}).includes('Sin conexión')`), 'stays (no bounce): ' + await where());
    });

    await t.test('5. app left open on the LAN, LAN goes down, app comes back: jumps to the remote address', async () => {
      lan.setDown(false);
      await remote.start();
      await b.navigate(`${lan.url}/?t=${TOKEN}`);
      assert.ok(await b.waitFor(connectedTo('PC-casa'), 9000), 'LAN connected: ' + await where());
      lan.setDown(true);
      await b.evaluate(`document.dispatchEvent(new Event('visibilitychange')), true`);
      assert.ok(await b.waitFor(`location.origin === '${remote.url}' && ${connectedTo('PC-remoto')}`, 14000), await where());
    });
  }));
