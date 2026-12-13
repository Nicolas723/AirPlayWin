// Control and Archivos tabs: Control = 3 big cards + Acciones pad; Archivos = Enviar al PC, En el PC,
// Últimas capturas (GET /api/captures), Portapapeles + «Explorar el PC». No horizontal scroll at 360 px.
// Run: node tests/web/cdp/tabs.test.mjs   (screenshots go to SHOTS_DIR if set)
import test from 'node:test';
import assert from 'node:assert/strict';
import path from 'node:path';
import { startMock, launchBrowser, withCleanup, TOKEN, connectedTo, sleep } from './harness.mjs';

const SHOTS = process.env.SHOTS_DIR;
const shot = async (b, name) => { if (SHOTS) await b.screenshot(path.join(SHOTS, name)); };
const visible = sel => `(() => { const e = document.querySelector(${JSON.stringify(sel)}); return !!e && e.getClientRects().length > 0; })()`;
const click = sel => `(document.querySelector(${JSON.stringify(sel)}).click(), true)`;
const tab = name => click(`#appNav [data-tab="${name}"]`);
const noHScroll = w => `document.documentElement.scrollWidth <= ${w}`;

async function open(track, opts, width = 390) {
  const pc = track(await startMock({ name: 'PC-casa', ...opts }));
  const b = track(await launchBrowser({ width }));
  await b.send('Emulation.setDeviceMetricsOverride', { width, height: 844, deviceScaleFactor: 1, mobile: true });
  await b.navigate(`${pc.url}/?t=${TOKEN}`);
  assert.ok(await b.waitFor(connectedTo('PC-casa'), 8000), 'connected');
  return { pc, b };
}

test('1. Control: three big cards and the Acciones pad; no horizontal scroll at 360 px', { timeout: 90000 }, () =>
  withCleanup(80000, async track => {
    const { b } = await open(track, { actions: [{ name: 'Spotify', icon: 'play', kind: 'app', target: 'spotify' }] }, 360);
    await b.evaluate(tab('control'));
    assert.ok(await b.waitFor(`${visible('#openRemote')} && ${visible('#actionsGrid')}`, 6000), 'cards and pad shown');
    assert.equal(await b.evaluate(`document.querySelectorAll('[data-tab-page="control"] .bigcard').length`), 3, 'three big cards');
    const names = await b.evaluate(`[...document.querySelectorAll('[data-tab-page="control"] .bigcard .bc-title')].map(e => e.textContent)`);
    assert.deepEqual(names, ['Ratón y teclado', 'Ver pantalla', 'Presentación']);
    assert.equal(await b.evaluate(`document.querySelectorAll('#ctlGrid').length`), 0, 'no leftover button grid');
    for (const id of ['#openRemote', '#openScreen', '#openPresent'])
      assert.ok(await b.evaluate(`document.querySelector('${id}').getBoundingClientRect().height >= 48`), `${id} is a 48px target`);
    assert.ok(await b.evaluate(noHScroll(360)), 'Control: no horizontal scroll');
    await b.evaluate(click('#openRemote'));
    assert.ok(await b.waitFor(visible('#remote'), 3000), 'Ratón y teclado opens');
    await b.evaluate(click('#remoteClose'));
    assert.ok(await b.waitFor(`!${visible('#remote')}`, 3000));
    for (const t of ['inicio', 'archivos', 'mas']) {
      await b.evaluate(tab(t)); await sleep(300);
      assert.ok(await b.evaluate(noHScroll(360)), `${t}: no horizontal scroll`);
    }
    assert.deepEqual(b.errors, []);
  }));

test('2. Archivos: Enviar, En el PC, Últimas capturas (2 items with size), Portapapeles, Explorar', { timeout: 90000 }, () =>
  withCleanup(80000, async track => {
    const { b } = await open(track);
    await b.evaluate(tab('archivos'));
    for (const id of ['#sendCard', '#pcCard', '#captures', '#clipCard', '#openFiles'])
      assert.ok(await b.waitFor(visible(id), 6000), `${id} shown`);
    assert.ok(await b.waitFor(`document.querySelectorAll('#capList [data-cap]').length === 2`, 6000), 'two captures');
    const rows = await b.evaluate(`[...document.querySelectorAll('#capList [data-cap]')].map(e => e.textContent)`);
    assert.ok(rows[0].includes('Captura 2026-12-13 10.30.00.png') && rows[0].includes(await b.evaluate('fmtSize(2400000)')), rows[0]);
    assert.ok(rows[1].includes('Clip 2026-12-13 10.38.00.mp4') && rows[1].includes(await b.evaluate('fmtSize(31457280)')), rows[1]);
    const href = await b.evaluate(`document.querySelector('#capList [data-cap] a[download]').href`);
    assert.match(href, /\/api\/fs\/file\?path=.*Captura.*&t=tok$/, 'download uses /api/fs/file');
    assert.match(await b.evaluate(`document.querySelector('#capList [data-cap] a.cap-view').href`), /&view=1$/, 'view inline');
    assert.ok(await b.evaluate(`!!document.querySelector('#clipImgFromPc') && !!document.querySelector('#clipText')`), 'text + image clipboard');
    // the catalog entry scrolls to the section
    await b.evaluate(tab('inicio'));
    await b.evaluate(`runEntry(entryById('captures'))`);
    assert.ok(await b.waitFor(`location.hash === '#archivos' && ${visible('#captures')}`, 3000), 'captures entry opens Archivos');
    assert.ok(await b.evaluate(noHScroll(390)));
    await b.evaluate(`window.scrollTo(0, 0)`); await sleep(300);
    assert.deepEqual(b.errors, []);
  }));

test('3. Archivos with control off: no Explorar, no Últimas capturas; send and clipboard stay', { timeout: 90000 }, () =>
  withCleanup(80000, async track => {
    const { b } = await open(track, { control: false });
    await b.evaluate(tab('archivos'));
    assert.ok(await b.waitFor(`${visible('#drop')} && ${visible('#clipCard')} && ${visible('#pcCard')}`, 6000), 'send, list, clipboard');
    await sleep(500);
    assert.equal(await b.evaluate(visible('#captures')), false, 'captures hidden');
    assert.equal(await b.evaluate(visible('#openFiles')), false, 'explore hidden');
    await b.evaluate(tab('control'));
    assert.ok(await b.waitFor(visible('#controlOff'), 3000), 'control-off hint');
    assert.deepEqual(b.errors, []);
  }));

test('4. screenshots of the four tabs at 390 px', { timeout: 90000 }, () =>
  withCleanup(80000, async track => {
    const { b } = await open(track, {
      actions: [{ name: 'Spotify', icon: 'play', kind: 'app', target: 'spotify' }, { name: 'Escritorio', icon: 'app-window', kind: 'keys', target: 'win+d' }],
      media: { title: 'Blinding Lights', artist: 'The Weeknd', app: 'Spotify', playing: true, canPlayPause: true, canNext: true, canPrev: true },
      audio: { volume: 64, muted: false, devices: [], system: null, app: null, apps: [] },
    });
    for (const [t, f] of [['inicio', 'task-11-inicio.png'], ['control', 'task-11-control.png'], ['archivos', 'task-11-archivos.png'], ['mas', 'task-11-mas.png']]) {
      await b.evaluate(tab(t)); await sleep(900);
      await shot(b, f);
    }
    assert.deepEqual(b.errors, []);
  }));
