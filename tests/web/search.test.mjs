import { test } from 'node:test';
import assert from 'node:assert/strict';
import { createRequire } from 'node:module';
const require = createRequire(import.meta.url);
const { normalize, searchCatalog } = require('../../src/AirPlayWin/FileShare/web/js/search.js');

const sample = [
  { id: 'sound', title: 'Sonido', subtitle: 'Volumen del PC', keywords: ['mute', 'volumen', 'audio'] },
  { id: 'mic', title: 'Micrófono', subtitle: 'Silenciar entrada', keywords: ['mute', 'microfono'] },
  { id: 'lock', title: 'Bloquear', subtitle: 'Bloquea el PC', keywords: ['sesion'] },
  { id: 'screenshot', title: 'Captura', subtitle: 'Pantalla del PC', keywords: ['imagen'] },
];

test('ignora tildes y mayúsculas', () => assert.equal(normalize('Micrófono SILENCIADO'), 'microfono silenciado'));
test('"mute" encuentra Sonido y Micro, título primero', () => {
  const r = searchCatalog(sample, 'mute').map(e => e.id);
  assert.deepEqual(r.slice(0, 2).sort(), ['mic', 'sound']);
});
test('consulta vacía no devuelve nada', () => assert.deepEqual(searchCatalog(sample, '  '), []));
test('el título pesa más que las palabras clave', () => {
  const r = searchCatalog(sample, 'sonido').map(e => e.id);
  assert.equal(r[0], 'sound');
});
test('todas las palabras deben coincidir', () => {
  assert.deepEqual(searchCatalog(sample, 'mute bloquear'), []);
});
