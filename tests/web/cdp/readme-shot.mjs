// Regenerates docs/screenshots/mobile-home.png (the README picture) from the real web app on the mock PC,
// with sample state only (no personal data). 520 x 932 px: a 390 px wide phone at 4/3 pixel ratio.
// Run: node tests/web/cdp/readme-shot.mjs [output.png]
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { startMock, launchBrowser, withCleanup, TOKEN, connectedTo, sleep } from './harness.mjs';

const HERE = path.dirname(fileURLToPath(import.meta.url));
const OUT = process.argv[2] || path.resolve(HERE, '../../../docs/screenshots/mobile-home.png');

await withCleanup(60000, async track => {
  const pc = track(await startMock({
    name: 'AirPlay-PC',
    quick: { soundMuted: false, micAvailable: true, micMuted: true, awake: false, clip: 'ready' },
    media: { title: 'Lofi beats', artist: 'Radio', app: 'Spotify', playing: true, canPlayPause: true, canNext: true, canPrev: true },
    audio: { volume: 64, muted: false, devices: [], system: null, app: null, apps: [] },
  }));
  const b = track(await launchBrowser({ width: 390, height: 699 }));
  await b.send('Emulation.setDeviceMetricsOverride', { width: 390, height: 699, deviceScaleFactor: 4 / 3, mobile: true });
  await b.navigate(`${pc.url}/?t=${TOKEN}`);
  if (!await b.waitFor(connectedTo('AirPlay-PC'), 8000)) throw new Error('not connected');
  if (!await b.waitFor(`document.querySelector('[data-pin="mic"] .qstate')?.textContent === 'Silenciado'`, 6000)) throw new Error('no quick state');
  await b.waitFor(`!document.querySelector('#mediaCard').hidden`, 4000);
  await sleep(800);
  await b.screenshot(OUT);
  console.log('saved', OUT);
});
