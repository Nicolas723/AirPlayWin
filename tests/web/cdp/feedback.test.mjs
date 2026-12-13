// Feedback of the quick actions: toggles say their new state (also from «Más», whose rows show the state),
// the clip is only "asked" of the Game Bar (and a failed key press says so), and switching «Permitir controlar
// el PC» back on brings the features back without reloading.
// Run: node tests/web/cdp/feedback.test.mjs
import test from 'node:test';
import assert from 'node:assert/strict';
import { startMock, launchBrowser, withCleanup, TOKEN, connectedTo, sleep } from './harness.mjs';

const text = sel => `(document.querySelector(${JSON.stringify(sel)})?.textContent || '')`;
const click = sel => `(document.querySelector(${JSON.stringify(sel)}).click(), true)`;
const toastIs = msg => `document.querySelector('#toast').classList.contains('show') && ${text('#toast')} === ${JSON.stringify(msg)}`;
const until = async (fn, ms) => { const end = Date.now() + ms; while (Date.now() < end) { if (fn()) return true; await sleep(100); } return false; };

async function open(track, opts) {
  const pc = track(await startMock({ name: 'PC-casa', ...opts }));
  const b = track(await launchBrowser());
  await b.navigate(`${pc.url}/?t=${TOKEN}`);
  assert.ok(await b.waitFor(connectedTo('PC-casa'), 8000), 'connected');
  return { pc, b };
}

test('toggles say their new state, from Inicio and from «Más» (whose row shows it)', { timeout: 90000 }, () =>
  withCleanup(80000, async track => {
    const { pc, b } = await open(track);
    assert.ok(await b.waitFor(`${text('[data-pin="sound"] .qstate')} === 'Activado'`, 6000), 'quick state loaded');

    await b.evaluate(click('[data-pin="sound"]'));
    assert.ok(await b.waitFor(toastIs('Sonido: silenciado'), 4000), 'toast after muting: ' + await b.evaluate(text('#toast')));

    // Mantener despierto isn't pinned by default: used from Más
    await b.evaluate(click('#appNav [data-tab="mas"]'));
    const row = '#masAll [data-entry="awake"]';
    assert.ok(await b.waitFor(`${text(row + ' .st')}.startsWith('Desactivado · ')`, 4000), 'Más row shows the state: ' + await b.evaluate(text(row + ' .st')));
    assert.equal(await b.evaluate(`document.querySelector('${row} .mas-open').getAttribute('aria-pressed')`), 'false');
    await b.evaluate(click(row + ' .mas-open'));
    assert.ok(await until(() => pc.opts.quickPosts.includes('awake'), 4000), 'POST awake');
    assert.ok(await b.waitFor(toastIs('Mantener despierto: activado'), 4000), 'toast: ' + await b.evaluate(text('#toast')));
    assert.ok(await b.waitFor(`${text(row + ' .st')}.startsWith('Activado · ')`, 4000), 'row now says Activado');
    assert.equal(await b.evaluate(`document.querySelector('${row} .mas-open').getAttribute('aria-pressed')`), 'true');
    await b.evaluate(click(row + ' .mas-open'));
    assert.ok(await b.waitFor(toastIs('Mantener despierto: desactivado'), 4000), 'toast after switching it off');

    // star and open button are apart (gap)
    const gap = await b.evaluate(`(() => { const r = document.querySelector('${row}'); return r.querySelector('.mas-star').getBoundingClientRect().left - r.querySelector('.mas-open').getBoundingClientRect().right; })()`);
    assert.ok(gap >= 8, 'gap between open and star: ' + gap);
    assert.deepEqual(b.errors, []);
  }));

test('clip: only "asked" of the Game Bar; a failed key press is reported', { timeout: 90000 }, () =>
  withCleanup(80000, async track => {
    const { pc, b } = await open(track);
    assert.ok(await b.waitFor(`${text('[data-pin="clip"] .qstate')} === 'Guardar'`, 6000), 'clip ready');
    await b.evaluate(click('[data-pin="clip"]'));
    assert.ok(await b.waitFor(toastIs('Pedido a la Game Bar de PC-casa…'), 4000), 'toast: ' + await b.evaluate(text('#toast')));

    pc.opts.clipKeysFail = true;
    await b.evaluate(click('[data-pin="clip"]'));
    assert.ok(await b.waitFor(toastIs('No se pudo pedir el clip a la Game Bar de PC-casa'), 4000), 'toast: ' + await b.evaluate(text('#toast')));
    assert.ok(await b.evaluate(`document.querySelector('#clipSheet').hidden`), 'not the setup sheet');
    assert.deepEqual(b.errors, []);
  }));

test('control switched back on: features come back without reloading', { timeout: 90000 }, () =>
  withCleanup(80000, async track => {
    const { pc, b } = await open(track, { control: false });
    assert.ok(await b.waitFor(`${text('[data-pin="lock"] .qstate')} === 'Desactivado en el PC'`, 6000), 'disabled at first');

    // back to the app after changing the setting on the PC
    pc.opts.control = true;
    await b.evaluate(`document.dispatchEvent(new Event('visibilitychange')), true`);
    assert.ok(await b.waitFor(`${text('[data-pin="lock"] .qstate')} !== 'Desactivado en el PC'`, 6000), 'Bloquear available again');
    assert.ok(await b.waitFor(`!document.querySelector('#controlCard').hidden && document.querySelector('#controlOff').hidden`, 6000), 'Control tab back');
    assert.ok(await b.waitFor(`!!document.querySelector('#masAll [data-entry="tasks"]')`, 4000), 'control features back in Más');

    // and off/on again while the page polls (/api/quick answering 200 again is enough)
    pc.opts.control = false;
    await b.evaluate(`loadQuick(), true`);
    assert.ok(await b.waitFor(`${text('[data-pin="lock"] .qstate')} === 'Desactivado en el PC'`, 6000), 'disabled again');
    pc.opts.control = true;
    await b.evaluate(`loadQuick(), true`);
    assert.ok(await b.waitFor(`${text('[data-pin="lock"] .qstate')} !== 'Desactivado en el PC' && !document.querySelector('#controlCard').hidden`, 6000), 'back after the poll');
    assert.deepEqual(b.errors, []);
  }));

test('back to the app on a slow network: the Control card stays when /api/info does not answer', { timeout: 90000 }, () =>
  withCleanup(80000, async track => {
    const { pc, b } = await open(track);
    await b.evaluate(click('#appNav [data-tab="control"]'));
    assert.ok(await b.waitFor(`!document.querySelector('#controlCard').hidden`, 6000), 'Control card shown');

    // /api/info hangs (loadControl gives up after 3 s): unknown is not "off"
    pc.opts.infoFail = 10;
    await b.evaluate(`document.dispatchEvent(new Event('visibilitychange')), true`);
    await sleep(4500);
    assert.ok(await b.evaluate(`!document.querySelector('#controlCard').hidden`), 'Control card still visible');
    assert.ok(await b.evaluate(`controlAllowed === true`), 'control still known as allowed');
    pc.opts.infoFail = 0;
    assert.deepEqual(b.errors, []);
  }));
