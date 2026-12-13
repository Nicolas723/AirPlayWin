import { test } from 'node:test';
import assert from 'node:assert/strict';
import { createRequire } from 'node:module';
const require = createRequire(import.meta.url);
const { loadPins, savePins, togglePin, movePin } = require('../../src/AirPlayWin/FileShare/web/js/pins.js');

function memStorage(initial = {}) {
  const m = new Map(Object.entries(initial));
  return {
    getItem: k => (m.has(k) ? m.get(k) : null),
    setItem: (k, v) => { m.set(k, String(v)); },
    removeItem: k => { m.delete(k); },
  };
}

test('descarta ids desconocidos y usa defaults si queda vacío', () => {
  const st = memStorage({ 'apw.pins.pc1': '["gone","alsogone"]' });
  assert.deepEqual(loadPins(st, 'pc1', new Set(['sound', 'mic']), ['sound']), ['sound']);
});
test('JSON corrupto → defaults', () => {
  const st = memStorage({ 'apw.pins.pc1': '{nope' });
  assert.deepEqual(loadPins(st, 'pc1', new Set(['sound']), ['sound']), ['sound']);
});
test('descarta duplicados y conserva los válidos', () => {
  const st = memStorage({ 'apw.pins.pc1': '["mic","gone","mic","sound"]' });
  assert.deepEqual(loadPins(st, 'pc1', new Set(['sound', 'mic']), ['sound']), ['mic', 'sound']);
});
test('fijados por PC', () => {
  const st = memStorage();
  const known = new Set(['sound', 'mic', 'lock']);
  savePins(st, 'pc1', ['mic']);
  savePins(st, 'pc2', ['lock', 'sound']);
  assert.deepEqual(loadPins(st, 'pc1', known, ['sound']), ['mic']);
  assert.deepEqual(loadPins(st, 'pc2', known, ['sound']), ['lock', 'sound']);
  assert.deepEqual(loadPins(st, 'pc3', known, ['sound']), ['sound']);
});
test('togglePin añade y quita sin mutar', () => {
  const a = ['a', 'b'];
  assert.deepEqual(togglePin(a, 'c'), ['a', 'b', 'c']);
  assert.deepEqual(togglePin(a, 'a'), ['b']);
  assert.deepEqual(a, ['a', 'b']);
});
test('movePin mueve y en los extremos no cambia nada', () => {
  assert.deepEqual(movePin(['a', 'b'], 'a', -1), ['a', 'b']);
  assert.deepEqual(movePin(['a', 'b'], 'b', 1), ['a', 'b']);
  assert.deepEqual(movePin(['a', 'b', 'c'], 'b', 1), ['a', 'c', 'b']);
  assert.deepEqual(movePin(['a', 'b'], 'zz', 1), ['a', 'b']);
});

test('savePins tolera localStorage inaccesible', () => {
  assert.equal(savePins({ setItem() { throw new Error('quota'); } }, 'pc', ['sound']), false);
});
