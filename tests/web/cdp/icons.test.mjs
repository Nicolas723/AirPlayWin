// Action pad: Phosphor icons only (no emoji on screen). Saved actions are drawn as they are (an emoji from an
// older page or a name an older PC cut to 8 characters is turned into its icon only when drawn) and nothing is
// saved on load; an icon picked in the editor survives load -> save -> load whatever its length. A PC with an
// older AirPlayWin (no /api/quick) gets the emoji of the icon, which its own page can show.
// Run: node tests/web/cdp/icons.test.mjs   (screenshots go to SHOTS_DIR if set)
import test from 'node:test';
import assert from 'node:assert/strict';
import path from 'node:path';
import { startMock, launchBrowser, withCleanup, TOKEN, connectedTo, sleep } from './harness.mjs';

const SHOTS = process.env.SHOTS_DIR;
const until = async (fn, ms) => { const end = Date.now() + ms; while (Date.now() < end) { if (fn()) return true; await sleep(100); } return false; };

// name of the icon drawn on each pad button (compared with what icon() renders)
const drawnIcons = `(() => {
  const html = n => { const t = document.createElement('span'); t.innerHTML = icon(n, 28); return t.innerHTML; };
  return [...document.querySelectorAll('#actionsGrid .act:not(.add) .em')].map(e => Object.keys(PHOSPHOR).find(n => html(n) === e.innerHTML) || '?');
})()`;
const noEmoji = `!new RegExp('[' + String.fromCharCode(92) + 'u2190-' + String.fromCharCode(92) + 'uFFFF]|' + String.fromCharCode(92) + 'p{Extended_Pictographic}', 'u').test(document.querySelector('#actionsGrid').textContent)`;

async function editIcon(b, index, iconName) {
  await b.evaluate(`document.querySelector('#actionsEdit').click(), true`);
  await b.evaluate(`document.querySelectorAll('#actionsGrid .act')[${index}].click(), true`);
  assert.ok(await b.waitFor(`!document.querySelector('#actionSheet').hidden`, 3000), 'editor open');
  await b.evaluate(`document.querySelector('#edIconGrid [data-icon="${iconName}"]').click(), true`);
  await b.evaluate(`document.querySelector('#actionForm').requestSubmit(), true`);
  assert.ok(await b.waitFor(`document.querySelector('#actionSheet').hidden`, 4000), 'editor closed after saving');
  await b.evaluate(`document.querySelector('#actionsEdit').click(), true`);
}

test('icons: drawn from what is saved, nothing saved on load, long names survive load -> save -> load', { timeout: 120000 }, () =>
  withCleanup(110000, async track => {
    const pc = track(await startMock({ name: 'PC-casa' }));
    pc.opts.actions = [
      { id: 'explorer', name: 'Explorador', icon: '📁', kind: 'folder', target: '%USERPROFILE%' },
      { id: 'downloads', name: 'Descargas', icon: '⬇️', kind: 'folder', target: '%USERPROFILE%\\Downloads' },
      { id: 'taskmgr', name: 'Tareas', icon: 'chart-ba', kind: 'keys', target: 'ctrl+shift+esc' },   // cut by an older PC
      { id: 'a3', name: 'Raro', icon: '🦄', kind: 'app', target: 'x.exe' },
      { id: 'a4', name: 'Nuevo', icon: 'gear', kind: 'app', target: 'y.exe' },
      { id: 'a5', name: 'Sin icono', icon: '', kind: 'keys', target: 'win+d' },
    ];
    const saved = JSON.stringify(pc.opts.actions);
    const b = track(await launchBrowser());
    await b.navigate(`${pc.url}/?t=${TOKEN}`);
    assert.ok(await b.waitFor(connectedTo('PC-casa'), 8000));
    assert.ok(await b.waitFor(`document.querySelectorAll('#actionsGrid .act').length === 7`, 8000), 'pad rendered');
    await sleep(800);

    assert.deepEqual(await b.evaluate(drawnIcons), ['folder', 'download-simple', 'chart-bar', 'rocket-launch', 'gear', 'keyboard']);
    assert.ok(await b.evaluate(noEmoji), 'no emoji in the action pad');
    assert.equal(pc.opts.actionsPuts, undefined, 'nothing saved on load');
    assert.equal(JSON.stringify(pc.opts.actions), saved, 'saved actions untouched');
    assert.equal(await b.evaluate(`getComputedStyle(document.querySelector('#dot')).backgroundColor`), 'rgb(48, 164, 108)', 'connected dot is green');

    // the editor shows the drawn icon; picking a long name saves it whole (the mock cuts like the PC, at 32)
    await b.evaluate(`document.querySelector('#actionsEdit').click(), true`);
    await b.evaluate(`document.querySelectorAll('#actionsGrid .act')[2].click(), true`);
    assert.equal(await b.evaluate(`document.querySelector('#edIconGrid [aria-checked="true"]')?.dataset.icon`), 'chart-bar', 'editor preselects chart-bar');
    await b.evaluate(`document.querySelector('#edCancel').click(), true`);
    await b.evaluate(`document.querySelector('#actionsEdit').click(), true`);
    await editIcon(b, 4, 'presentation-chart');
    assert.ok(await until(() => pc.opts.actionsPuts === 1, 4000), 'one save, after the edit');
    assert.equal(pc.opts.actions[4].icon, 'presentation-chart', 'long icon name stored whole');
    assert.deepEqual(pc.opts.actions.map(a => a.icon), ['📁', '⬇️', 'chart-ba', '🦄', 'presentation-chart', ''], 'the other actions are sent as they were');

    // load again: same icons, still nothing saved by loading
    await b.navigate(`${pc.url}/?t=${TOKEN}`);
    assert.ok(await b.waitFor(`document.querySelectorAll('#actionsGrid .act').length === 7`, 8000), 'pad rendered again');
    await sleep(800);
    assert.deepEqual(await b.evaluate(drawnIcons), ['folder', 'download-simple', 'chart-bar', 'rocket-launch', 'presentation-chart', 'keyboard']);
    assert.equal(pc.opts.actionsPuts, 1, 'no save on the second load');
    assert.deepEqual(b.errors, []);

    if (SHOTS) {
      await b.evaluate(`document.querySelector('#appNav [data-tab="control"]').click(), true`);
      await sleep(400);
      await b.evaluate(`document.querySelector('#actionsCard').scrollIntoView(), true`);
      await b.screenshot(path.join(SHOTS, 'icons-actions.png'));
    }
  }));

test('icons: a PC with an older AirPlayWin gets emoji, not icon names', { timeout: 90000 }, () =>
  withCleanup(80000, async track => {
    const pc = track(await startMock({ name: 'PC-viejo', quick: 404 }));
    pc.opts.actions = [
      { id: 'explorer', name: 'Explorador', icon: '📁', kind: 'folder', target: '%USERPROFILE%' },
      { id: 'calc', name: 'Calculadora', icon: '🧮', kind: 'app', target: 'calc.exe' },
    ];
    const b = track(await launchBrowser());
    await b.navigate(`${pc.url}/?t=${TOKEN}`);
    assert.ok(await b.waitFor(connectedTo('PC-viejo'), 8000));
    assert.ok(await b.waitFor(`document.querySelectorAll('#actionsGrid .act').length === 3`, 8000), 'pad rendered');
    assert.ok(await b.waitFor(`quickStatus === 'old'`, 6000), 'older PC detected');
    assert.deepEqual(await b.evaluate(drawnIcons), ['folder', 'calculator']);
    assert.equal(pc.opts.actionsPuts, undefined, 'nothing saved on load');

    await editIcon(b, 0, 'download-simple');
    assert.ok(await until(() => pc.opts.actionsPuts === 1, 4000), 'saved after the edit');
    assert.deepEqual(pc.opts.actions.map(a => a.icon), ['⬇️', '🧮'], 'emoji sent to the older PC');
    assert.deepEqual(await b.evaluate(drawnIcons), ['download-simple', 'calculator'], 'still drawn as icons');
    assert.deepEqual(b.errors, []);
  }));
