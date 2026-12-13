import { test } from 'node:test';
import assert from 'node:assert/strict';
import { createRequire } from 'node:module';
const require = createRequire(import.meta.url);
const { PHOSPHOR, icon, emojiToIcon, EMOJI_ICONS } = require('../../src/AirPlayWin/FileShare/web/js/icons.js');

const REQUIRED = `speaker-high speaker-x microphone microphone-slash record camera lock coffee monitor-play cursor-click
presentation-chart squares-four music-notes speaker-hifi arrows-down-up folder-open clipboard-text film-strip app-window
chart-bar sun power pulse bell globe lightning question house game-controller folder-simple dots-three magnifying-glass
star push-pin x check eye square pencil-simple plus caret-left caret-right`.split(/\s+/);

test('emojiToIcon maps known emoji and falls back to star', () => {
  assert.equal(emojiToIcon('📁'), 'folder');
  assert.equal(emojiToIcon('⬇️'), 'download-simple');
  assert.equal(emojiToIcon('⌨️'), 'keyboard');
  assert.equal(emojiToIcon('🦄'), 'star');
  assert.equal(emojiToIcon(''), 'star');
});

test('icon() renders an aria-hidden svg and falls back to square', () => {
  const s = icon('check', 30);
  assert.match(s, /^<svg viewBox="0 0 256 256" width="30" height="30" fill="currentColor" aria-hidden="true">/);
  assert.ok(icon('nope').includes(PHOSPHOR.square));
  assert.equal(icon('constructor').includes(PHOSPHOR.square), true);
  assert.equal(icon('toString').includes(PHOSPHOR.square), true);
  assert.match(icon('x'), /width="22" height="22"/);
});

test('every required icon exists', () => {
  for (const n of REQUIRED) assert.ok(PHOSPHOR[n], `missing ${n}`);
});

test('every emoji mapping target exists', () => {
  for (const [e, n] of Object.entries(EMOJI_ICONS)) assert.ok(PHOSPHOR[n], `${e} -> ${n} missing`);
});
