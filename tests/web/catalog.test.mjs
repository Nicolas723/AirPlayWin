import { test } from 'node:test';
import assert from 'node:assert/strict';
import { createRequire } from 'node:module';
const require = createRequire(import.meta.url);
const { PHOSPHOR } = require('../../src/AirPlayWin/FileShare/web/js/icons.js');
const { searchCatalog } = require('../../src/AirPlayWin/FileShare/web/js/search.js');
const { CATALOG, DEFAULT_PINS, SECTIONS } = require('../../src/AirPlayWin/FileShare/web/js/catalog.js');

const TITLES = {
  sound: 'Sonido', mic: 'Micrófono', clip: 'Clip 30 s', screenshot: 'Captura', lock: 'Bloquear', awake: 'Mantener despierto',
  'screen-live': 'Ver pantalla', touchpad: 'Ratón y teclado', presentation: 'Presentación', actions: 'Acciones',
  media: 'Sonando en el PC', 'pc-audio': 'Audio del PC', files: 'Enviar y recibir', explore: 'Explorar el PC',
  clipboard: 'Portapapeles', captures: 'Últimas capturas', windows: 'Ventanas', tasks: 'Tareas', display: 'Brillo',
  power: 'Energía', status: 'Estado del PC', push: 'Notificaciones', remote: 'Fuera de casa', shortcut: 'Atajo de iOS', help: 'Ayuda',
};
const KINDS = ['toggle', 'action', 'screen', 'sheet'];
const ids = list => list.map(e => e.id);

test('el catálogo tiene exactamente las entradas acordadas, con sus títulos', () => {
  assert.deepEqual(Object.fromEntries(CATALOG.map(e => [e.id, e.title])), TITLES);
});

test('ids únicos', () => {
  assert.equal(new Set(ids(CATALOG)).size, CATALOG.length);
});

test('cada entrada está completa y su icono existe en PHOSPHOR', () => {
  for (const e of CATALOG) {
    assert.ok(e.title, `${e.id}: title`);
    assert.equal(typeof e.subtitle, 'string', `${e.id}: subtitle`);
    assert.ok(Object.prototype.hasOwnProperty.call(PHOSPHOR, e.icon), `${e.id}: icon ${e.icon} not in PHOSPHOR`);
    assert.ok(Object.prototype.hasOwnProperty.call(SECTIONS, e.section), `${e.id}: section ${e.section}`);
    assert.ok(KINDS.includes(e.kind), `${e.id}: kind ${e.kind}`);
    assert.ok(Array.isArray(e.keywords) && e.keywords.length >= 1, `${e.id}: keywords`);
    assert.equal(typeof e.pinnable, 'boolean', `${e.id}: pinnable`);
    assert.equal(typeof e.requiresControl, 'boolean', `${e.id}: requiresControl`);
    assert.equal(typeof e.run, 'function', `${e.id}: run`);
    if (e.tab !== undefined) assert.ok(['home', 'control', 'files'].includes(e.tab), `${e.id}: tab ${e.tab}`);
    if (e.kind === 'toggle') assert.equal(typeof e.state, 'function', `${e.id}: toggles have state()`);
  }
});

test('las secciones son las del diseño', () => {
  assert.deepEqual(Object.keys(SECTIONS), ['audio', 'screen', 'system', 'files', 'connection', 'help']);
});

test('los fijados por defecto existen y se pueden fijar', () => {
  assert.deepEqual(DEFAULT_PINS, ['sound', 'mic', 'clip', 'screenshot', 'lock', 'screen-live']);
  for (const id of DEFAULT_PINS) {
    const e = CATALOG.find(x => x.id === id);
    assert.ok(e, `${id} missing`);
    assert.ok(e.pinnable, `${id} not pinnable`);
  }
});

test('lo que controla el PC está marcado requiresControl', () => {
  const needs = ['sound', 'mic', 'awake', 'clip', 'screenshot', 'lock', 'screen-live', 'touchpad', 'presentation', 'actions',
    'explore', 'captures', 'windows', 'tasks', 'display', 'power'];
  for (const e of CATALOG) assert.equal(e.requiresControl, needs.includes(e.id), e.id);
});

test('estado de los interruptores en español', () => {
  const by = id => CATALOG.find(e => e.id === id);
  const q = { soundMuted: true, micAvailable: true, micMuted: false, awake: true, clip: 'needs-setup' };
  assert.equal(by('sound').state(q), 'Silenciado');
  assert.equal(by('sound').state({ ...q, soundMuted: false }), 'Activado');
  assert.equal(by('mic').state(q), 'Activado');
  assert.equal(by('mic').state({ ...q, micMuted: true }), 'Silenciado');
  assert.equal(by('awake').state(q), 'Activado');
  assert.equal(by('awake').state({ ...q, awake: false }), 'Desactivado');
  assert.equal(by('clip').state(q), 'Configurar');
  assert.equal(by('clip').state({ ...q, clip: 'ready' }), 'Guardar');
});

test('buscar «apagar» encuentra Energía y «volumen» Audio del PC', () => {
  assert.ok(ids(searchCatalog(CATALOG, 'apagar')).includes('power'));
  assert.ok(ids(searchCatalog(CATALOG, 'volumen')).includes('pc-audio'));
});

test('buscar «mute» encuentra Sonido y Micrófono', () => {
  assert.deepEqual(ids(searchCatalog(CATALOG, 'mute')).sort(), ['mic', 'sound']);
});
