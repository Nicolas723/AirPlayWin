// Action pad shows Phosphor icons (no emoji), migrates old emoji actions and saves them back; takes screenshots.
// Run: node tests/web/cdp/icons.test.mjs   (screenshots go to SHOTS_DIR if set)
import test from 'node:test';
import assert from 'node:assert/strict';
import path from 'node:path';
import { startMock, launchBrowser, withCleanup, TOKEN, connectedTo } from './harness.mjs';

const SHOTS = process.env.SHOTS_DIR;

test('action pad uses icons, migrates emoji, green connected dot', { timeout: 90000 }, () =>
  withCleanup(80000, async track => {
    const pc = track(await startMock({ name: 'PC-casa' }));
    pc.opts.actions = [
      { id: 'a1', name: 'Carpeta', icon: '📁', kind: 'folder', target: 'C:/Users' },
      { id: 'a2', name: 'Web', icon: '🌐', kind: 'url', target: 'https://x' },
      { id: 'a3', name: 'Raro', icon: '🦄', kind: 'app', target: 'x.exe' },
      { id: 'a4', name: 'Nuevo', icon: 'gear', kind: 'app', target: 'y.exe' },
      { id: 'a5', name: 'Sin icono', icon: '', kind: 'keys', target: 'win+d' },
    ];
    const b = track(await launchBrowser());
    await b.navigate(`${pc.url}/?t=${TOKEN}`);
    assert.ok(await b.waitFor(connectedTo('PC-casa'), 8000));
    assert.ok(await b.waitFor(`document.querySelectorAll('#actionsGrid .act').length === 6`, 8000), 'pad rendered');
    await b.sleep(500);

    assert.equal(await b.evaluate(`getComputedStyle(document.querySelector('#dot')).backgroundColor`), 'rgb(48, 164, 108)', 'connected dot is green');
    assert.equal(await b.evaluate(`document.querySelectorAll('#actionsGrid .act svg').length`), 6, 'every button has an svg icon');
    const emoji = await b.evaluate(`new RegExp('[' + String.fromCharCode(92) + 'u2190-' + String.fromCharCode(92) + 'uFFFF]|' + String.fromCharCode(92) + 'p{Extended_Pictographic}', 'u').test(document.querySelector('#actionsGrid').textContent)`);
    assert.equal(emoji, false, 'no emoji in the action pad');
    assert.deepEqual(pc.opts.actions.map(a => a.icon), ['folder', 'globe', 'star', 'gear', ''], 'migrated icons saved back');
    assert.equal(pc.opts.actionsPuts, 1);
    assert.deepEqual(b.errors, []);

    // the actions card lives on the Control tab
    if (SHOTS) {
      await b.screenshot(path.join(SHOTS, 'task-9-home.png'));
      await b.evaluate(`(document.querySelector('.app-nav button[data-page="control"]') || [...document.querySelectorAll('.app-nav button')].find(x => /control/i.test(x.textContent))).click()`);
      await b.sleep(400);
      await b.evaluate(`document.querySelector('#actionsCard').scrollIntoView()`);
      await b.screenshot(path.join(SHOTS, 'task-9-actions.png'));
      await b.evaluate(`document.querySelector('#actionsEdit').click()`);
      await b.sleep(200);
      await b.evaluate(`document.querySelector('#actionsGrid .act').click()`);
      await b.sleep(300);
      await b.screenshot(path.join(SHOTS, 'task-9-editor.png'));
    }
  }));
