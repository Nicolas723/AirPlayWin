// Classic script: shares the global scope with the other /app/js files; load order is set in index.html.

// ---------- PC screen (screenshots, optional live refresh) ----------
let monitors = [], monIndex = null, shotLive = false, shotTimer = 0, shotLoading = false;
function shotUrl(full) {
  const w = full ? 3840 : Math.min(2560, Math.round(innerWidth * (devicePixelRatio || 1)));
  return `${current.url}/api/screen?i=${monIndex ?? 0}&w=${w}&t=${encodeURIComponent(current.token)}&_=${Date.now()}`;
}
function loadShot() {
  if (shotLoading || $('#screenView').hidden || !current?.token) return;
  shotLoading = true;
  const img = new Image();
  img.onload = () => { $('#shotImg').src = img.src; $('#shot').querySelector('.state')?.remove(); shotLoading = false; if (shotLive) shotTimer = setTimeout(loadShot, 700); };
  img.onerror = () => {
    shotLoading = false;
    if (!$('#shot').querySelector('.state')) $('#shot').appendChild(el(`<div class="state"><strong>No se pudo capturar</strong>¿El PC está bloqueado o el control desactivado?</div>`));
    if (shotLive) shotTimer = setTimeout(loadShot, 2000);
  };
  img.src = shotUrl(false);
  $('#shotOpen').href = shotUrl(true);
}
function renderMonitors() {
  const box = $('#monitors');
  box.innerHTML = '';
  box.hidden = monitors.length < 2;
  for (const m of monitors) {
    const b = el(`<button type="button" role="radio" aria-checked="${m.i === monIndex}">${esc(m.name)}${m.primary ? ' · principal' : ''}</button>`);
    b.onclick = () => { monIndex = m.i; store.set('monitor', m.i); renderMonitors(); if (shotLive) startStream(); else loadShot(); };
    box.appendChild(b);
  }
}
// live: JPEG frames over a WebSocket; each frame is acknowledged once shown (flow control)
let liveWs = null, liveUrl = null, fpsCount = 0, fpsTimer = 0, shotControl = false;
$('#streamProfile').value = store.get('streamProfile', 'balanced');
$('#streamProfile').addEventListener('change', () => {
  store.set('streamProfile', $('#streamProfile').value);
  if (shotLive) startStream();
});
function startStream() {
  stopStream();
  const profile = store.get('streamProfile', 'balanced');
  const limits = { smooth: 1280, balanced: 1920, sharp: 2560 };
  const nativeWidth = monitors.find(m => m.i === monIndex)?.w || 2560;
  const w = profile === 'max' ? nativeWidth : (limits[profile] || limits.balanced);
  const url = `${current.url.replace(/^http/, 'ws')}/api/screen/live?i=${monIndex ?? 0}&w=${w}&q=${profile}&t=${encodeURIComponent(current.token)}`;
  let ws;
  try { ws = new WebSocket(url); } catch { return false; }
  ws.binaryType = 'blob';
  liveWs = ws;
  ws.onmessage = e => {
    if (!(e.data instanceof Blob)) return;
    const u = URL.createObjectURL(e.data);
    const img = $('#shotImg');
    img.onload = () => { if (liveUrl) URL.revokeObjectURL(liveUrl); liveUrl = u; fpsCount++; if (ws.readyState === 1) ws.send('{"t":"ack"}'); };
    img.src = u;
    $('#shot').querySelector('.state')?.remove();
  };
  ws.onclose = () => {
    if (liveWs !== ws) return;
    liveWs = null;
    if (shotLive && !$('#screenView').hidden) setTimeout(() => { if (shotLive && !liveWs) startStream(); }, 1500);
  };
  clearInterval(fpsTimer);
  fpsTimer = setInterval(() => { $('#shotFps').textContent = fpsCount + ' fps'; fpsCount = 0; }, 1000);
  $('#shotFps').hidden = false;
  return true;
}
function stopStream() {
  const ws = liveWs; liveWs = null;
  if (ws) ws.close();
  clearInterval(fpsTimer);
  $('#shotFps').hidden = true;
}
function setLive(on) {
  shotLive = on;
  clearTimeout(shotTimer);
  $('#shotLive').classList.toggle('live', on);
  $('#shotLive').innerHTML = svg(on ? '<rect x="6" y="5" width="4" height="14" rx="1"/><rect x="14" y="5" width="4" height="14" rx="1"/>' : '<circle cx="12" cy="12" r="4" fill="currentColor"/><circle cx="12" cy="12" r="9"/>', 18) + (on ? 'Pausar' : 'En directo');
  if (on) { if (!startStream()) loadShot(); }
  else { stopStream(); if (shotControl) setControl(false); }
}
function setControl(on) {
  shotControl = on;
  $('#shot').classList.toggle('control', on);
  $('#shotControl').classList.toggle('live', on);
  $('#shotControl').innerHTML = svg('<path d="M9 11V5a2 2 0 0 1 4 0v6M13 10a2 2 0 0 1 4 0v2M17 11a2 2 0 0 1 4 0v4a7 7 0 0 1-7 7h-1a7 7 0 0 1-6-3.5L4 14a2 2 0 0 1 3.4-2L9 14"/>', 18) + (on ? 'Controlando' : 'Controlar');
  if (on && !shotLive) setLive(true);
  if (on) toast('Toca la imagen para hacer clic en el PC');
}
// touch on the picture (control mode): tap = click there, drag = drag, long press = right click
const shotImg = $('#shotImg');
let st0 = null, stDrag = false, stLong = 0, stRaf = 0, stPending = null;
function frac(t) {
  const r = shotImg.getBoundingClientRect();
  return { x: (t.clientX - r.left) / r.width, y: (t.clientY - r.top) / r.height };
}
function liveSend(m) { if (liveWs && liveWs.readyState === 1) liveWs.send(JSON.stringify(m)); }
function absSoon(p) {
  stPending = p;
  if (!stRaf) stRaf = requestAnimationFrame(() => { stRaf = 0; if (stPending) liveSend({ t: 'abs', ...stPending }); stPending = null; });
}
shotImg.addEventListener('touchstart', e => {
  if (!shotControl || e.touches.length !== 1) return;
  e.preventDefault();
  const t = e.touches[0];
  st0 = { x: t.clientX, y: t.clientY }; stDrag = false;
  liveSend({ t: 'abs', ...frac(t) });
  clearTimeout(stLong);
  stLong = setTimeout(() => { if (st0 && !stDrag) { liveSend({ t: 'click', b: 'right' }); buzz(); st0 = null; } }, 550);
}, { passive: false });
shotImg.addEventListener('touchmove', e => {
  if (!shotControl || !st0) return;
  e.preventDefault();
  const t = e.touches[0];
  if (!stDrag && Math.hypot(t.clientX - st0.x, t.clientY - st0.y) > 8) { stDrag = true; clearTimeout(stLong); liveSend({ t: 'down', b: 'left' }); }
  if (stDrag) absSoon(frac(t));
}, { passive: false });
shotImg.addEventListener('touchend', e => {
  if (!shotControl) return;
  e.preventDefault();
  clearTimeout(stLong);
  if (!st0) return;   // long press already handled
  const t = e.changedTouches[0];
  if (stDrag) { liveSend({ t: 'abs', ...frac(t) }); liveSend({ t: 'up', b: 'left' }); }
  else liveSend({ t: 'click', b: 'left' });
  st0 = null; stDrag = false;
}, { passive: false });
shotImg.addEventListener('click', e => {   // desktop browsers
  if (!shotControl || 'ontouchstart' in window) return;
  liveSend({ t: 'abs', ...frac(e) }); liveSend({ t: 'click', b: 'left' });
});
$('#shotControl').onclick = () => setControl(!shotControl);
setControl(false); shotControl = false;
async function openScreen() {
  if (!current?.token) return;
  window.AirPlayWinAndroid?.setLandscape?.(true);
  $('#screenTitle').textContent = 'Pantalla · ' + current.name;
  $('#screenView').hidden = false;
  document.body.style.overflow = 'hidden';
  $('#shotImg').removeAttribute('src');
  setLive(false);
  try {
    const r = await api('/api/screens');
    if (r.status === 403) { toast('El control del PC está desactivado en los ajustes del PC'); return; }
    monitors = r.ok ? await r.json() : [];
  } catch { monitors = []; }
  const saved = store.get('monitor', null);
  monIndex = (monitors.find(m => m.i === saved) || monitors.find(m => m.primary) || monitors[0])?.i ?? 0;
  renderMonitors();
  loadShot();
}
$('#shotRefresh').innerHTML = svg('<path d="M20 11a8 8 0 1 0-2.3 5.7"/><path d="M20 4v7h-7"/>', 18) + 'Actualizar';
$('#shotOpen').innerHTML = svg('<path d="M15 3h6v6M9 21H3v-6M21 3l-7 7M3 21l7-7"/>', 18) + 'Completa';
if (window.AirPlayWinAndroid) $('#shotOpen').target = '_self';
$('#shotRefresh').onclick = loadShot;
$('#shotLive').onclick = () => setLive(!shotLive);
$('#screenClose').onclick = () => { setControl(false); setLive(false); $('#screenView').hidden = true; document.body.style.overflow = ''; window.AirPlayWinAndroid?.setLandscape?.(false); };
$('#ctlGrid').appendChild(el('<button class="btn secondary" id="openScreen" type="button"></button>'));
$('#openScreen').innerHTML = svg('<rect x="3" y="4" width="18" height="12" rx="2"/><path d="M8 20h8M12 16v4"/><circle cx="12" cy="10" r="2.5"/>', 20) + 'Ver pantalla';
$('#openScreen').onclick = openScreen;
document.addEventListener('visibilitychange', () => {
  if (document.hidden) { clearTimeout(shotTimer); stopStream(); }
  else if (shotLive && !$('#screenView').hidden) startStream();
});
