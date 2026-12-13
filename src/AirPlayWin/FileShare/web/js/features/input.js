// Classic script: shares the global scope with the other /app/js files; load order is set in index.html.

// ---------- remote control: touchpad + keyboard ----------
let controlAllowed = false;
const looksLikeUrl = t => /^https?:\/\/\S+$/i.test(t.trim()) || /^(www\.)?[\w-]+(\.[\w-]+)*\.[a-z]{2,}(:\d+)?(\/\S*)?$/i.test(t.trim());
function updateOpenBtn() { $('#openOnPc').hidden = !(controlAllowed && looksLikeUrl($('#clipText').value)); }
$('#clipText').addEventListener('input', updateOpenBtn);
$('#openOnPc').innerHTML = svg('<path d="M14 4h6v6M20 4l-9 9"/><path d="M18 14v5a1 1 0 0 1-1 1H5a1 1 0 0 1-1-1V7a1 1 0 0 1 1-1h5"/>', 18) + 'Abrir en el navegador del PC';
$('#openOnPc').onclick = async () => {
  try {
    const r = await api('/api/open', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ url: $('#clipText').value.trim() }) });
    if (r.status === 403) { toast('El control del PC está desactivado en los ajustes del PC'); return; }
    if (!r.ok) throw 0;
    toast('Abierto en ' + current.name);
  } catch (e) { if (e?.message !== 'unauthorized') toast('No se pudo abrir el enlace'); }
};
let ws = null, wsWanted = false, wsPc = null, pendMove = null, moveRaf = 0;
async function loadControl() {
  const pc = current;
  let allowed = null;   // null: the PC couldn't be asked (unknown, not "off")
  try { allowed = !!(await (await fetchT(pc.url + '/api/info', {}, 3000)).json()).control; } catch {}
  // unknown (slow network on coming back to the app): keep what is shown rather than hiding the Control card
  if (pc !== current || allowed === null) return;
  $('#controlCard').hidden = !allowed;
  controlAllowed = allowed;
  updateOpenBtn();
  shellSetControl(allowed);
  if (allowed) loadCaptures();
}
function wsSend(msg) { if (ws && ws.readyState === 1) ws.send(JSON.stringify(msg)); }
function connectRemote() {
  if (!wsWanted || !current?.token) return;
  wsPc = current;
  const url = current.url.replace(/^http/, 'ws') + '/api/input?t=' + encodeURIComponent(current.token);
  try { ws = new WebSocket(url); } catch { ws = null; return; }
  ws.onopen = () => { $('#remoteDot').classList.remove('off'); };
  ws.onclose = () => {
    $('#remoteDot').classList.add('off');
    ws = null;
    if (wsWanted) setTimeout(connectRemote, 1200);
  };
  ws.onerror = () => {};
}
function openRemote() {
  if (!current?.token) return;
  $('#remoteTitle').textContent = 'Touchpad · ' + current.name;
  $('#remote').hidden = false;
  document.body.style.overflow = 'hidden';
  wsWanted = true;
  if (!ws || wsPc !== current) { if (ws) ws.close(); connectRemote(); }
}
function closeRemote() {
  $('#remote').hidden = true;
  document.body.style.overflow = '';
  wsWanted = false;
  $('#kbdSink').blur();
  if (ws) ws.close();
}
$('#openRemote').innerHTML = bigCard('cursor-click', 'Ratón y teclado', 'Touchpad y teclado para el PC');
$('#openRemote').onclick = openRemote;
$('#remoteClose').onclick = closeRemote;

// pointer movement: coalesced to one message per animation frame, with acceleration
function queueMove(dx, dy) {
  const speed = Math.hypot(dx, dy);
  const gain = 1.4 + Math.min(speed, 40) * 0.09;   // slow = precise, fast = covers the screen
  if (!pendMove) pendMove = { dx: 0, dy: 0 };
  pendMove.dx += dx * gain; pendMove.dy += dy * gain;
  if (!moveRaf) moveRaf = requestAnimationFrame(() => {
    moveRaf = 0;
    const m = pendMove; pendMove = null;
    if (m && (Math.abs(m.dx) >= .5 || Math.abs(m.dy) >= .5)) wsSend({ t: 'move', dx: Math.round(m.dx), dy: Math.round(m.dy) });
  });
}
const pad = $('#pad');
let tStart = 0, tMoved = 0, tMax = 0, last = null, lastTap = 0, dragging = false, scrollRest = 0;
const center = touches => { let x = 0, y = 0; for (const t of touches) { x += t.clientX; y += t.clientY; } return { x: x / touches.length, y: y / touches.length }; };
pad.addEventListener('touchstart', e => {
  e.preventDefault();
  if (e.touches.length === 1) {
    tStart = Date.now(); tMoved = 0; tMax = 1;
    if (tStart - lastTap < 300) { dragging = true; pad.classList.add('dragging'); wsSend({ t: 'down', b: 'left' }); }
  }
  tMax = Math.max(tMax, e.touches.length);
  last = center(e.touches);
  pad.classList.add('active');
}, { passive: false });
pad.addEventListener('touchmove', e => {
  e.preventDefault();
  const c = center(e.touches);
  const dx = c.x - last.x, dy = c.y - last.y;
  last = c;
  tMoved += Math.abs(dx) + Math.abs(dy);
  if (e.touches.length >= 2) {
    scrollRest += -dy / 28;                     // finger up = scroll down, like an iPhone
    const n = Math.trunc(scrollRest * 4) / 4;
    if (n) { scrollRest -= n; wsSend({ t: 'scroll', dy: n }); }
  } else queueMove(dx, dy);
}, { passive: false });
pad.addEventListener('touchend', e => {
  e.preventDefault();
  if (e.touches.length) { last = center(e.touches); return; }
  pad.classList.remove('active');
  const quick = Date.now() - tStart < 250 && tMoved < 10;
  if (dragging) { dragging = false; pad.classList.remove('dragging'); wsSend({ t: 'up', b: 'left' }); lastTap = 0; return; }
  if (quick) {
    if (tMax >= 2) { wsSend({ t: 'click', b: 'right' }); lastTap = 0; }
    else { wsSend({ t: 'click', b: 'left' }); lastTap = Date.now(); }
  }
}, { passive: false });
pad.addEventListener('touchcancel', () => {
  pad.classList.remove('active');
  if (dragging) { dragging = false; pad.classList.remove('dragging'); wsSend({ t: 'up', b: 'left' }); }
});
// desktop browsers: mouse drag on the pad also works (handy for testing)
let mDown = null;
pad.addEventListener('mousedown', e => { mDown = { x: e.clientX, y: e.clientY, t: Date.now(), moved: 0 }; });
window.addEventListener('mousemove', e => { if (!mDown) return; const dx = e.clientX - mDown.x, dy = e.clientY - mDown.y; mDown.x = e.clientX; mDown.y = e.clientY; mDown.moved += Math.abs(dx) + Math.abs(dy); queueMove(dx, dy); });
window.addEventListener('mouseup', () => { if (mDown && mDown.moved < 6 && Date.now() - mDown.t < 300) wsSend({ t: 'click', b: 'left' }); mDown = null; });
$('#btnLeft').onclick = () => wsSend({ t: 'click', b: 'left' });
$('#btnRight').onclick = () => wsSend({ t: 'click', b: 'right' });

// keyboard: a hidden textarea receives the iPhone keyboard; a one-space baseline detects backspace
const KEYS = [
  ['Esc', { k: 'esc' }], ['Tab', { k: 'tab' }], ['⌫', { k: 'backspace' }], ['Intro', { k: 'enter' }],
  ['←', { k: 'left' }], ['↑', { k: 'up' }], ['↓', { k: 'down' }], ['→', { k: 'right' }],
  ['Win', { k: 'win' }], ['Copiar', { k: 'c', m: ['ctrl'] }], ['Pegar', { k: 'v', m: ['ctrl'] }],
  ['Deshacer', { k: 'z', m: ['ctrl'] }], ['Todo', { k: 'a', m: ['ctrl'] }], ['Alt+Tab', { k: 'tab', m: ['alt'] }],
  ['Escritorio', { k: 'd', m: ['win'] }], ['Cerrar', { k: 'f4', m: ['alt'] }],
];
for (const [label, key] of KEYS) {
  const b = el(`<button type="button">${esc(label)}</button>`);
  b.onclick = () => wsSend({ t: 'key', ...key });
  $('#keys').appendChild(b);
}
const sink = $('#kbdSink');
const BASE = ' ';
let composing = false;
function resetSink() { sink.value = BASE; sink.setSelectionRange(1, 1); }
$('#kbBtn').onclick = () => { resetSink(); sink.focus(); };
sink.addEventListener('compositionstart', () => { composing = true; });
sink.addEventListener('compositionend', () => { composing = false; flushSink(); });
sink.addEventListener('input', () => { if (!composing) flushSink(); });
function flushSink() {
  const v = sink.value;
  if (v.length < BASE.length) { wsSend({ t: 'key', k: 'backspace' }); }
  else if (v !== BASE) {
    const text = v.startsWith(BASE) ? v.slice(BASE.length) : v;
    if (text) wsSend({ t: 'text', s: text });
  }
  resetSink();
}
document.addEventListener('visibilitychange', () => { if (document.hidden && ws) ws.close(); else if (!document.hidden && wsWanted && !ws) connectRemote(); });
