// Tab shell (Inicio · Control · Archivos · Más), pinned quick actions, «Más» with search, back navigation,
// and the availability rules: control off on the PC, an older PC without /api/quick, clip needing setup.
// Run: node tests/web/cdp/shell.test.mjs   (screenshots go to SHOTS_DIR if set)
import test from 'node:test';
import assert from 'node:assert/strict';
import path from 'node:path';
import { startMock, launchBrowser, withCleanup, TOKEN, connectedTo, sleep } from './harness.mjs';

const SHOTS = process.env.SHOTS_DIR;
const shot = async (b, name) => { if (SHOTS) await b.screenshot(path.join(SHOTS, name)); };

const visible = sel => `(() => { const e = document.querySelector(${JSON.stringify(sel)}); return !!e && e.getClientRects().length > 0; })()`;
const attr = (sel, a) => `document.querySelector(${JSON.stringify(sel)})?.getAttribute(${JSON.stringify(a)})`;
const text = sel => `(document.querySelector(${JSON.stringify(sel)})?.textContent || '')`;
const click = sel => `(document.querySelector(${JSON.stringify(sel)}).click(), true)`;
const tab = name => click(`#appNav [data-tab="${name}"]`);
const pinIds = `[...document.querySelectorAll('#pinGrid [data-pin]')].map(e => e.dataset.pin)`;
const resultIds = `[...document.querySelectorAll('#masResults [data-entry]')].map(e => e.dataset.entry)`;
const search = q => `(() => { const i = document.querySelector('#masSearch'); i.value = ${JSON.stringify(q)};
  i.dispatchEvent(new Event('input', { bubbles: true })); return true; })()`;
const until = async (fn, ms) => { const end = Date.now() + ms; while (Date.now() < end) { if (fn()) return true; await sleep(100); } return false; };

async function open(track, opts) {
  const pc = track(await startMock({ name: 'PC-casa', ...opts }));
  const b = track(await launchBrowser());
  await b.navigate(`${pc.url}/?t=${TOKEN}`);
  assert.ok(await b.waitFor(connectedTo('PC-casa'), 8000), 'connected');
  return { pc, b };
}

test('1. Inicio shows the 6 default pins with name and state; Micrófono toggles', { timeout: 90000 }, () =>
  withCleanup(80000, async track => {
    const { pc, b } = await open(track, {
      media: { title: 'Blinding Lights', artist: 'The Weeknd', app: 'Spotify', playing: true, canPlayPause: true, canNext: true, canPrev: true },
      audio: { volume: 64, muted: false, devices: [], system: null, app: null, apps: [] },
    });
    assert.ok(await b.waitFor(visible('[data-tab-page="inicio"]'), 4000), 'Inicio is the first tab');
    assert.ok(await b.waitFor(`${pinIds}.length === 6`, 6000), 'six pins');
    assert.deepEqual(await b.evaluate(pinIds), ['sound', 'mic', 'clip', 'screenshot', 'lock', 'screen-live']);
    assert.ok(await b.waitFor(`${attr('[data-pin="mic"]', 'aria-label')} === 'Micrófono activado'`, 6000), 'quick state loaded');
    const tiles = await b.evaluate(`[...document.querySelectorAll('#pinGrid [data-pin]')].map(e => [e.querySelector('.qname').textContent, e.querySelector('.qstate').textContent])`);
    assert.deepEqual(tiles.map(t => t[0]), ['Sonido', 'Micrófono', 'Clip 30 s', 'Captura', 'Bloquear', 'Ver pantalla']);
    for (const [n, s] of tiles) assert.ok(s.trim(), `${n} has a state line`);
    assert.equal(tiles[0][1], 'Activado');
    assert.equal(tiles[2][1], 'Guardar');
    assert.equal(await b.evaluate(`getComputedStyle(document.querySelector('#appNav button')).fontSize`), '12px', 'tab labels are 12px');

    await b.evaluate(click('[data-pin="mic"]'));
    assert.ok(await until(() => pc.opts.quickPosts.includes('mic'), 4000), 'POST /api/quick {"id":"mic"}');
    assert.ok(await b.waitFor(`${attr('[data-pin="mic"]', 'aria-label')} === 'Micrófono silenciado'`, 4000), 'button reads «Micrófono silenciado»');
    assert.equal(await b.evaluate(attr('[data-pin="mic"]', 'aria-pressed')), 'true');
    assert.equal(await b.evaluate(text('[data-pin="mic"] .qstate')), 'Silenciado');
    await b.waitFor(visible('#mediaCard'), 3000);
    await sleep(400);
    await shot(b, 'task-10-inicio.png');
    assert.deepEqual(b.errors, []);
  }));

test('2. Más: «mute» finds Sonido and Micrófono; starring Tareas pins it on Inicio', { timeout: 90000 }, () =>
  withCleanup(80000, async track => {
    const { b } = await open(track);
    await b.evaluate(tab('mas'));
    assert.ok(await b.waitFor(visible('#masSearch'), 3000), 'search box shown');
    assert.ok(await b.waitFor(`location.hash === '#mas'`, 2000), 'route #mas');
    await b.evaluate(search('mute'));
    assert.ok(await b.waitFor(`${resultIds}.length === 2`, 3000), 'two results');
    assert.deepEqual((await b.evaluate(resultIds)).sort(), ['mic', 'sound']);
    await sleep(300);
    await shot(b, 'task-10-mas-mute.png');

    const star = '#masAll [data-entry="tasks"] .mas-star';
    assert.equal(await b.evaluate(attr(star, 'aria-pressed')), 'false');
    assert.equal(await b.evaluate(attr(star, 'aria-label')), 'Fijar Tareas en Inicio');
    await b.evaluate(click(star));
    assert.equal(await b.evaluate(attr(star, 'aria-pressed')), 'true');
    assert.equal(await b.evaluate(attr(star, 'aria-label')), 'Quitar Tareas de Inicio');

    await b.evaluate('location.reload(), true');
    await sleep(500);
    assert.ok(await b.waitFor(`!!document.querySelector('#appNav [data-tab="inicio"]')`, 6000));
    await b.evaluate(tab('inicio'));
    assert.ok(await b.waitFor(`${pinIds}.includes('tasks')`, 6000), 'Tareas pinned after reload');
    assert.equal(await b.evaluate(text('[data-pin="tasks"] .qname')), 'Tareas');
    assert.deepEqual(b.errors, []);
  }));

test('3. Tareas opened from Más; back returns to Más with the search intact', { timeout: 90000 }, () =>
  withCleanup(80000, async track => {
    const { b } = await open(track);
    await b.evaluate(tab('mas'));
    await b.evaluate(search('tareas'));
    assert.ok(await b.waitFor(`${resultIds}[0] === 'tasks'`, 3000), 'Tareas found');
    await b.evaluate(click('#masResults [data-entry="tasks"] .mas-open'));
    assert.ok(await b.waitFor(`${visible('#tasksView')} && location.hash === '#mas/tasks'`, 3000), 'Tareas open at #mas/tasks');

    await b.evaluate('history.back(), true');
    assert.ok(await b.waitFor(`!${visible('#tasksView')} && location.hash === '#mas'`, 3000), 'back closes Tareas');
    assert.ok(await b.evaluate(visible('#masSearch')), 'Más shown');
    assert.equal(await b.evaluate(`document.querySelector('#masSearch').value`), 'tareas', 'search kept');
    assert.deepEqual(await b.evaluate(resultIds), ['tasks'], 'results kept');

    // closing with its own X also leaves the history in step
    await b.evaluate(click('#masResults [data-entry="tasks"] .mas-open'));
    assert.ok(await b.waitFor(`location.hash === '#mas/tasks'`, 3000));
    await b.evaluate(click('#taskClose'));
    assert.ok(await b.waitFor(`location.hash === '#mas' && !${visible('#tasksView')}`, 3000), 'X goes back to #mas');

    // a detail screen inside Más (Estado del PC) and back
    await b.evaluate(search('estado'));
    await b.evaluate(click('#masResults [data-entry="status"] .mas-open'));
    assert.ok(await b.waitFor(`location.hash === '#mas/status' && ${visible('#masDetail')} && !${visible('#masList')}`, 3000), 'detail screen');
    await b.evaluate('history.back(), true');
    assert.ok(await b.waitFor(`location.hash === '#mas' && ${visible('#masList')}`, 3000), 'back to the list');
    assert.deepEqual(b.errors, []);
  }));

test('4. control off on the PC: control features leave search and Más, pinned ones are disabled', { timeout: 90000 }, () =>
  withCleanup(80000, async track => {
    const { pc, b } = await open(track, { control: false });
    assert.ok(await b.waitFor(`${attr('[data-pin="lock"]', 'aria-disabled')} === 'true'`, 6000), 'Bloquear disabled');
    assert.equal(await b.evaluate(text('[data-pin="lock"] .qstate')), 'Desactivado en el PC');
    await b.evaluate(click('[data-pin="lock"]'));
    await sleep(500);
    assert.deepEqual(pc.opts.quickPosts, [], 'a disabled pin sends nothing');
    await sleep(300);
    await shot(b, 'task-10-control-off-inicio.png');

    await b.evaluate(tab('mas'));
    await b.evaluate(search('tareas'));
    await sleep(300);
    assert.deepEqual(await b.evaluate(resultIds), [], 'Tareas not found');
    assert.equal(await b.evaluate(`!!document.querySelector('#masAll [data-entry="tasks"]')`), false, 'Tareas not listed in Más');
    assert.equal(await b.evaluate(`!!document.querySelector('#masAll [data-entry="push"]')`), true, 'the rest is listed');
    await shot(b, 'task-10-control-off-mas.png');
    assert.deepEqual(b.errors, []);
  }));

test('5. older PC without /api/quick: toggles disabled, Archivos still works', { timeout: 90000 }, () =>
  withCleanup(80000, async track => {
    const { b } = await open(track, { quick: 404 });
    for (const id of ['sound', 'mic', 'clip', 'screenshot']) {
      assert.ok(await b.waitFor(`${attr(`[data-pin="${id}"]`, 'aria-disabled')} === 'true'`, 6000), `${id} disabled`);
      assert.equal(await b.evaluate(text(`[data-pin="${id}"] .qstate`)), 'Actualiza AirPlayWin en ese PC');
    }
    for (const id of ['lock', 'screen-live']) assert.notEqual(await b.evaluate(attr(`[data-pin="${id}"]`, 'aria-disabled')), 'true', `${id} enabled`);
    await sleep(300);
    await shot(b, 'task-10-old-pc-inicio.png');

    await b.evaluate(tab('archivos'));
    assert.ok(await b.waitFor(`${visible('#drop')} && ${text('#files')}.includes('La carpeta está vacía')`, 6000), 'Archivos works');
    assert.ok(await b.evaluate(`location.hash === '#archivos'`));
    assert.deepEqual(b.errors, []);
  }));

test('6. clip needing setup opens the sheet that offers the capture settings', { timeout: 90000 }, () =>
  withCleanup(80000, async track => {
    const { pc, b } = await open(track, { quick: { soundMuted: false, micAvailable: true, micMuted: false, awake: false, clip: 'needs-setup' } });
    assert.ok(await b.waitFor(`${text('[data-pin="clip"] .qstate')} === 'Configurar'`, 6000), 'clip says Configurar');
    await b.evaluate(click('[data-pin="clip"]'));
    assert.ok(await until(() => pc.opts.quickPosts.includes('clip'), 4000), 'clip posted');
    assert.ok(await b.waitFor(`${visible('#clipSheet')} && ${text('#clipSheet')}.includes('Abrir ajustes de captura')`, 4000), 'setup sheet');
    assert.ok(await b.evaluate(`location.hash === '#inicio/clip-setup'`), 'sheet has its own history entry');
    await sleep(300);
    await shot(b, 'task-10-clip-setup.png');
    await b.evaluate(click('#clipSettingsBtn'));
    assert.ok(await until(() => pc.opts.quickPosts.includes('clip-settings'), 4000), 'POST clip-settings');
    assert.ok(await b.waitFor(`!${visible('#clipSheet')} && location.hash === '#inicio'`, 4000), 'sheet closed, back on #inicio');
    assert.deepEqual(b.errors, []);
  }));

test('7. back returns to the screen the catalog came from (another tab, or a Más screen opened from Inicio)', { timeout: 90000 }, () =>
  withCleanup(80000, async track => {
    const { b } = await open(track);
    // Más → search → an entry that lives in Archivos → back: Más with the query
    await b.evaluate(tab('mas'));
    await b.evaluate(search('portapapeles'));
    assert.ok(await b.waitFor(`${resultIds}[0] === 'clipboard'`, 3000));
    await b.evaluate(click('#masResults [data-entry="clipboard"] .mas-open'));
    assert.ok(await b.waitFor(`location.hash === '#archivos' && ${visible('#clipCard')}`, 3000), 'Portapapeles in Archivos');
    await b.evaluate('history.back(), true');
    assert.ok(await b.waitFor(`location.hash === '#mas' && ${visible('#masSearch')}`, 3000), 'back to Más: ' + await b.evaluate('location.hash'));
    assert.equal(await b.evaluate(`document.querySelector('#masSearch').value`), 'portapapeles', 'query kept');
    assert.deepEqual(await b.evaluate(resultIds), ['clipboard']);

    // pin Estado del PC, open it from Inicio → back (and its own back button) return to Inicio
    await b.evaluate(click('#masAll [data-entry="status"] .mas-star'));
    await b.evaluate(tab('inicio'));
    assert.ok(await b.waitFor(`!!document.querySelector('[data-pin="status"]')`, 3000));
    await b.evaluate(click('[data-pin="status"]'));
    assert.ok(await b.waitFor(`location.hash === '#mas/status' && ${visible('#masDetail')}`, 3000), 'Estado del PC open');
    await b.evaluate('history.back(), true');
    assert.ok(await b.waitFor(`location.hash === '#inicio' && ${visible('#pinGrid')}`, 3000), 'back to Inicio: ' + await b.evaluate('location.hash'));
    await b.evaluate(click('[data-pin="status"]'));
    assert.ok(await b.waitFor(`location.hash === '#mas/status'`, 3000));
    assert.match(await b.evaluate(text('#masBack')), /Inicio/, 'its back button names Inicio');
    await b.evaluate(click('#masBack'));
    assert.ok(await b.waitFor(`location.hash === '#inicio' && ${visible('#pinGrid')}`, 3000), 'its back button returns to Inicio');
    assert.deepEqual(b.errors, []);
  }));

test('8. quick-state updates keep the focus on the tile (and on the edit arrow)', { timeout: 90000 }, () =>
  withCleanup(80000, async track => {
    const { pc, b } = await open(track);
    assert.ok(await b.waitFor(`${attr('[data-pin="mic"]', 'aria-label')} === 'Micrófono activado'`, 6000));
    await b.evaluate(`(window.__t = document.querySelector('[data-pin="sound"]'), window.__t.focus(), true)`);
    await b.evaluate(`loadQuick().then(() => true)`);   // a poll with the same state
    assert.ok(await b.evaluate(`document.activeElement === window.__t && document.body.contains(window.__t)`), 'unchanged state: tile not rebuilt, focus kept');

    await b.evaluate(`(document.querySelector('[data-pin="mic"]').focus(), document.querySelector('[data-pin="mic"]').click(), true)`);
    assert.ok(await b.waitFor(`${attr('[data-pin="mic"]', 'aria-label')} === 'Micrófono silenciado'`, 4000));
    assert.equal(await b.evaluate(`document.activeElement?.dataset.pin`), 'mic', 'focus stays on Micrófono after toggling');

    await b.evaluate(click('#pinEdit'));
    await b.evaluate(`(document.querySelector('[data-pin="clip"] [data-move="1"]').focus(), true)`);
    pc.opts.quick.soundMuted = true;                  // a poll with a changed state rebuilds the grid
    await b.evaluate(`loadQuick().then(() => true)`);
    assert.equal(await b.evaluate(`document.activeElement?.closest('[data-pin]')?.dataset.pin + ':' + document.activeElement?.dataset.move`), 'clip:1',
      'edit arrow keeps the focus');
    assert.deepEqual(b.errors, []);
  }));
