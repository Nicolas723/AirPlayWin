// Action pad with the real Windows icons: app / folder / link buttons show the PNG the PC extracts
// (/api/actions/<id>/icon); without one (404, older PC) they fall back to the Phosphor icon; never emoji.
// The editor offers «Icono del programa (automático)» first for those kinds.
// Run: node tests/web/cdp/actionicons.test.mjs
import test from 'node:test';
import assert from 'node:assert/strict';
import { startMock, launchBrowser, withCleanup, TOKEN, connectedTo, solidPng } from './harness.mjs';

const ACTIONS = () => [
  { id: 'calc', name: 'Calculadora', icon: 'auto', kind: 'app', target: 'calc.exe' },
  { id: 'dl', name: 'Descargas', icon: 'auto', kind: 'folder', target: '%USERPROFILE%\\Downloads' },
  { id: 'yt', name: 'YouTube', icon: '▶️', kind: 'url', target: 'https://www.youtube.com' },     // saved by an older page
  { id: 'tm', name: 'Tareas', icon: '📊', kind: 'keys', target: 'ctrl+shift+esc' },
  { id: 'game', name: 'Juego', icon: 'game-controller', kind: 'app', target: 'C:\\Games\\game.exe' },   // picked by hand
];
const btn = i => `document.querySelectorAll('#actionsGrid .act')[${i}]`;
const hasImg = i => `!!${btn(i)}.querySelector('img')`;
const imgLoaded = i => `(() => { const im = ${btn(i)}.querySelector('img'); return !!im && im.complete && im.naturalWidth > 0; })()`;
const hasSvg = i => `!!${btn(i)}.querySelector('.em svg') && !${btn(i)}.querySelector('img')`;
const click = expr => `(${expr}.click(), true)`;

async function open(track, opts = {}) {
  const pc = track(await startMock({
    name: 'PC-casa', actions: ACTIONS(), actionIcons: { calc: solidPng(64), yt: solidPng(64, [220, 60, 60, 255]) }, ...opts,
  }));
  const b = track(await launchBrowser());
  await b.navigate(`${pc.url}/?t=${TOKEN}`);
  assert.ok(await b.waitFor(connectedTo('PC-casa'), 8000), 'connected');
  await b.evaluate(click(`document.querySelector('#appNav [data-tab="control"]')`));
  assert.ok(await b.waitFor(`document.querySelectorAll('#actionsGrid .act').length === 6`, 6000), 'pad drawn');
  return { pc, b };
}

test('app / folder / link buttons show the Windows icon, or the Phosphor one without it; no emoji', { timeout: 90000 }, () =>
  withCleanup(80000, async track => {
    const { pc, b } = await open(track);
    assert.ok(await b.waitFor(imgLoaded(0), 6000), 'Calculadora shows its PNG');
    assert.ok(await b.waitFor(imgLoaded(2), 6000), 'YouTube (emoji from an older page) shows the browser PNG');
    assert.ok(await b.waitFor(hasSvg(1), 6000), 'Descargas: 404 -> Phosphor icon');
    assert.ok(await b.evaluate(hasSvg(3)), 'a keyboard shortcut uses its Phosphor icon');
    assert.ok(await b.evaluate(hasSvg(4)), 'an icon picked by hand wins over the Windows icon');

    const src = await b.evaluate(`${btn(0)}.querySelector('img').getAttribute('src')`);
    assert.match(src, new RegExp(`/api/actions/calc/icon\\?t=${TOKEN}&v=[a-z0-9]+$`));
    assert.equal(await b.evaluate(`${btn(0)}.querySelector('img').alt`), '', 'decorative: the name is next to it');
    const box = await b.evaluate(`(() => { const r = ${btn(0)}.querySelector('img').getBoundingClientRect(); return [r.width, r.height]; })()`);
    assert.deepEqual(box, [32, 32]);
    assert.deepEqual([...new Set(pc.opts.iconRequests.map(r => r.id))].sort(), ['calc', 'dl', 'yt'], 'only app / folder / link buttons ask for an icon');

    const text = await b.evaluate(`document.querySelector('#actionsGrid').textContent`);
    assert.doesNotMatch(text, /\p{Extended_Pictographic}/u, 'no emoji in the pad: ' + text);

    // redrawn (editing on and off): the failed icon is not asked again and nothing flickers back to an image
    const before = pc.opts.iconRequests.filter(r => r.id === 'dl').length;
    await b.evaluate(click(`document.querySelector('#actionsEdit')`));
    await b.evaluate(click(`document.querySelector('#actionsEdit')`));
    assert.ok(await b.evaluate(hasSvg(1)), 'Descargas still the Phosphor icon');
    assert.equal(pc.opts.iconRequests.filter(r => r.id === 'dl').length, before, 'no new request for a known 404');
    assert.deepEqual(b.errors, []);
  }));

test('a changed target asks for a new icon (v= follows the target)', { timeout: 90000 }, () =>
  withCleanup(80000, async track => {
    const { pc, b } = await open(track);
    assert.ok(await b.waitFor(imgLoaded(0), 6000));
    const v1 = await b.evaluate(`new URL(${btn(0)}.querySelector('img').src).searchParams.get('v')`);
    await b.evaluate(`(actions[0] = { ...actions[0], target: 'C:\\\\Windows\\\\System32\\\\notepad.exe' }, renderActions(), true)`);
    const v2 = await b.evaluate(`new URL(${btn(0)}.querySelector('img').src).searchParams.get('v')`);
    assert.notEqual(v1, v2);
    assert.deepEqual(b.errors, []);
  }));

test('editor: «Icono del programa (automático)» first for apps, folders and links', { timeout: 90000 }, () =>
  withCleanup(80000, async track => {
    const { pc, b } = await open(track);
    const auto = `document.querySelector('#edIconGrid [data-icon="auto"]')`;
    await b.evaluate(click(`document.querySelector('#actionsEdit')`));
    await b.evaluate(click(btn(0)));
    assert.ok(await b.waitFor(`!document.querySelector('#actionSheet').hidden`, 3000), 'editor open');
    assert.equal(await b.evaluate(`document.querySelector('#edIconGrid button').dataset.icon`), 'auto', 'automatic is the first option');
    assert.equal(await b.evaluate(`${auto}.textContent.trim()`), 'Icono del programa (automático)');
    assert.equal(await b.evaluate(`${auto}.getAttribute('aria-checked')`), 'true');
    assert.ok(await b.evaluate(`${auto}.getBoundingClientRect().height >= 48`), 'tap target');

    // pick a Phosphor icon: saved as its name, drawn without the Windows icon
    await b.evaluate(click(`document.querySelector('#edIconGrid [data-icon="calculator"]')`));
    await b.evaluate(click(`document.querySelector('#actionForm button[type="submit"]')`));
    assert.ok(await b.waitFor(`document.querySelector('#actionSheet').hidden`, 4000), 'saved');
    assert.equal(pc.opts.actions[0].icon, 'calculator');
    assert.ok(await b.waitFor(hasSvg(0), 3000), 'Calculadora now the Phosphor calculator');

    // back to automatic
    await b.evaluate(click(btn(0)));
    await b.evaluate(click(auto));
    await b.evaluate(click(`document.querySelector('#actionForm button[type="submit"]')`));
    assert.ok(await b.waitFor(`document.querySelector('#actionSheet').hidden`, 4000));
    assert.equal(pc.opts.actions[0].icon, 'auto');
    assert.ok(await b.waitFor(imgLoaded(0), 4000), 'Windows icon again');

    // a keyboard shortcut has no Windows icon: no automatic option
    await b.evaluate(click(btn(3)));
    assert.ok(await b.evaluate(`${auto}.hidden`), 'no automatic option for shortcuts');
    assert.equal(await b.evaluate(`document.querySelector('#edIcon').value`), 'chart-bar', 'the emoji shown as its icon');
    // switching the kind to an app offers it again; back to keys with automatic chosen falls back to the kind icon
    await b.evaluate(`(document.querySelector('#edKind').value = 'app', document.querySelector('#edKind').onchange(), true)`);
    assert.ok(await b.evaluate(`!${auto}.hidden`));
    await b.evaluate(click(auto));
    await b.evaluate(`(document.querySelector('#edKind').value = 'keys', document.querySelector('#edKind').onchange(), true)`);
    assert.ok(await b.evaluate(`${auto}.hidden`));
    assert.notEqual(await b.evaluate(`document.querySelector('#edIcon').value`), 'auto');
    await b.evaluate(click(`document.querySelector('#edCancel')`));

    // a new action starts as an app with the automatic icon
    await b.evaluate(click(`document.querySelector('#actionsGrid .act.add')`));
    assert.equal(await b.evaluate(`document.querySelector('#edIcon').value`), 'auto');
    assert.deepEqual(b.errors, []);
  }));

test('an older PC (no /api/quick, no icons): Phosphor icons, and "auto" is sent to it as an emoji', { timeout: 90000 }, () =>
  withCleanup(80000, async track => {
    const { pc, b } = await open(track, { quick: 404, actionIcons: {} });
    assert.ok(await b.waitFor(`quickStatus === 'old'`, 6000), 'known as an older PC');
    assert.ok(await b.waitFor(hasSvg(0) + ` && ${hasSvg(1)} && ${hasSvg(2)}`, 6000), 'Phosphor icons');
    await b.evaluate(click(`document.querySelector('#actionsEdit')`));
    await b.evaluate(click(btn(1)));
    await b.evaluate(click(`document.querySelector('#actionForm button[type="submit"]')`));
    assert.ok(await b.waitFor(`document.querySelector('#actionSheet').hidden`, 4000), 'saved');
    assert.equal(pc.opts.actions[1].icon, '📁', 'an older PC shows the icon field as text');
    assert.deepEqual(b.errors, []);
  }));
