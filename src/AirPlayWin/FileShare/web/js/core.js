// Classic script: shares the global scope with the other /app/js files; load order is set in index.html.

const $ = s => document.querySelector(s);
const ORIGIN = location.origin;
const STAY = new URLSearchParams(location.search).has('stay');   // read before the URL is rewritten
const ARRIVED_BY_FALLBACK = new URLSearchParams(location.search).has('fb');   // we were redirected here: never bounce back
const OPEN_SHORTCUT = location.hash === '#atajo';                 // deep link: open the Shortcut setup
const DEVICE = /iPad/.test(navigator.userAgent) ? 'iPad' : /iPhone/.test(navigator.userAgent) ? 'iPhone' : /Android/i.test(navigator.userAgent) ? 'Android' : 'Navegador';

// ---------- helpers ----------
const ICONS = {
  image: '<rect x="3" y="4" width="18" height="16" rx="2.5"/><circle cx="9" cy="10" r="1.6"/><path d="m20 16-5-5-8 8"/>',
  video: '<rect x="3" y="6" width="13" height="12" rx="2"/><path d="m16 10 5-3v10l-5-3"/>',
  audio: '<path d="M9 18V5l11-2v13"/><circle cx="6" cy="18" r="3"/><circle cx="17" cy="16" r="3"/>',
  doc:   '<path d="M14 3H7a2 2 0 0 0-2 2v14a2 2 0 0 0 2 2h10a2 2 0 0 0 2-2V8z"/><path d="M14 3v5h5M9 13h6M9 17h6"/>',
  zip:   '<path d="M21 8v11a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V8"/><path d="M1 3h22v5H1zM10 12h4"/>',
  other: '<path d="M14 3H7a2 2 0 0 0-2 2v14a2 2 0 0 0 2 2h10a2 2 0 0 0 2-2V8z"/><path d="M14 3v5h5"/>',
  pc:    '<rect x="3" y="4" width="18" height="12" rx="2"/><path d="M8 20h8M12 16v4"/>',
  lock:  '<rect x="5" y="11" width="14" height="10" rx="2"/><path d="M8 11V8a4 4 0 0 1 8 0v3"/>',
};
const svg = (paths, size = 22, sw = 2) =>
  `<svg width="${size}" height="${size}" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="${sw}" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">${paths}</svg>`;
function kind(name) {
  const e = (/\.([^.]+)$/.exec(name) || [, ''])[1].toLowerCase();
  if (/^(jpe?g|png|gif|webp|heic|heif|bmp|tiff?)$/.test(e)) return 'image';
  if (/^(mp4|mov|m4v|avi|mkv|webm|3gp)$/.test(e)) return 'video';
  if (/^(mp3|m4a|aac|wav|flac|ogg|aiff?)$/.test(e)) return 'audio';
  if (/^(pdf|docx?|xlsx?|pptx?|txt|rtf|csv|pages|numbers|key|md)$/.test(e)) return 'doc';
  if (/^(zip|rar|7z|tar|gz)$/.test(e)) return 'zip';
  return 'other';
}
const tile = name => `<div class="tile">${svg(ICONS[kind(name)])}</div>`;
function fmtSize(b) {
  const u = ['B', 'KB', 'MB', 'GB']; let i = 0;
  while (b >= 1024 && i < u.length - 1) { b /= 1024; i++; }
  return (i ? b.toFixed(b < 10 ? 1 : 0) : b) + ' ' + u[i];
}
function el(html) { const t = document.createElement('template'); t.innerHTML = html.trim(); return t.content.firstElementChild; }
function esc(s) { return String(s).replace(/[&<>"']/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c])); }
let toastTimer;
function toast(msg) {
  const t = $('#toast');
  t.innerHTML = svg('<path d="M20 6 9 17l-5-5"/>', 18, 2.6) + esc(msg);
  t.classList.add('show');
  clearTimeout(toastTimer);
  toastTimer = setTimeout(() => t.classList.remove('show'), 2800);
}
const store = {
  get(k, d) { try { return JSON.parse(localStorage.getItem('apw.' + k)) ?? d; } catch { return d; } },
  set(k, v) { try { localStorage.setItem('apw.' + k, JSON.stringify(v)); } catch {} },
};
function setPage(page) {
  const selected = ['home', 'files', 'control', 'pc'].includes(page) ? page : 'home';
  store.set('page', selected);
  document.querySelectorAll('[data-page]').forEach(card => card.classList.toggle('page-active', card.dataset.page === selected));
  document.querySelectorAll('#appNav [data-tab]').forEach(tab => {
    if (tab.dataset.tab === selected) tab.setAttribute('aria-current', 'page');
    else tab.removeAttribute('aria-current');
  });
  window.scrollTo({ top: 0, behavior: 'smooth' });
}
$('#appNav').querySelectorAll('[data-tab]').forEach(tab => tab.addEventListener('click', () => setPage(tab.dataset.tab)));
$('#homeFiles').onclick = () => setPage('files');
$('#homeControl').onclick = () => setPage('control');
setPage(store.get('page', 'home'));
async function fetchT(url, opts = {}, ms = 4000) {
  // the timer races the request: a stuck name lookup (e.g. an unreachable *.local) can ignore abort()
  const c = new AbortController(); let t;
  const timeout = new Promise((_, reject) => { t = setTimeout(() => { c.abort(); reject(new Error('timeout')); }, ms); });
  try { return await Promise.race([fetch(url, { cache: 'no-store', ...opts, signal: c.signal }), timeout]); }
  finally { clearTimeout(t); }
}

// ---------- PCs: tokens per PC id, the one this page came from is "origin" ----------
let pcs = [];                       // [{id, name, url, token, self}]
let current = null;                 // selected pc
let originInfo = null;
const tokens = () => store.get('tokens', {});      // id -> token
function saveToken(id, token) { const t = tokens(); if (token) t[id] = token; else delete t[id]; store.set('tokens', t); }

async function boot() {
  const params = new URLSearchParams(location.search);
  try {
    originInfo = await (await fetchT('/api/info', {}, FALLBACK_MS)).json();
  } catch { if (!goToOtherAddress()) setStatus(null); return; }
  fallbackLocked = false;   // connected: a later failure is a new situation (left home, Tailscale off…)

  if (params.get('t')) saveToken(originInfo.id, params.get('t'));
  if (!tokens()[originInfo.id] && params.get('k')) {
    // first visit from the QR code: pair with the session key
    try {
      const r = await fetchT('/api/pair', { method: 'POST', headers: { 'Content-Type': 'application/json' },
                                             body: JSON.stringify({ key: params.get('k'), device: DEVICE }) });
      if (r.ok) { saveToken(originInfo.id, (await r.json()).token); toast('Dispositivo vinculado'); }
    } catch {}
  }
  const token = tokens()[originInfo.id];
  if (token) {
    // keep the token in the address so "Add to Home Screen" saves a working link
    history.replaceState(null, '', '/?t=' + encodeURIComponent(token));
    $('#manifest').href = '/manifest.webmanifest?t=' + encodeURIComponent(token);
    if (await moveToStableHost(token)) return;
  }
  pcs = [{ id: originInfo.id, name: originInfo.name, url: ORIGIN, token, self: true }];
  current = pcs[0];
  showInstallHint();
  await loadPeers();
  const wanted = store.get('selected', null);
  select(pcs.find(p => p.id === wanted && p.token) || pcs[0], true);
  if (OPEN_SHORTCUT && current?.token) $('#shortcutBtn').click();
  setInterval(loadPeers, 15000);
  setInterval(() => refresh(), 5000);
  rememberAddresses();
}

// ---------- one icon at home and away: automatic fallback between the LAN and Tailscale addresses ----------
// The other address is remembered while connected (outside, the PC can't be asked). The redirect carries this
// iPhone's credential, so the other origin (its own storage) is paired at once, without the 6-digit code.
const FALLBACK_MS = 5000;
let fallbackLocked = ARRIVED_BY_FALLBACK;
function otherAddress() {
  const a = store.get('alt', null);
  if (!a) return null;
  if (ORIGIN === a.remote) return a.lan;
  return a.remote && a.remote !== ORIGIN ? a.remote : null;
}
function goToOtherAddress() {
  const a = store.get('alt', null), target = otherAddress();
  const token = a && tokens()[a.id];
  if (fallbackLocked || !target || !token) return false;
  fallbackLocked = true;
  setStatus(null, 'Sin conexión: probando la otra dirección…');
  location.replace(`${target}/?t=${encodeURIComponent(token)}&fb=1`);
  return true;
}
async function rememberAddresses() {
  if (!originInfo) return;
  const prev = store.get('alt', null);
  const a = prev && prev.id === originInfo.id ? { ...prev } : { id: originInfo.id };
  const lanName = originInfo.host ? `http://${originInfo.host}:${originInfo.port}` : null;
  if (onTailnet(location.hostname)) {
    a.remote = ORIGIN;
    a.lan = a.lan || lanName;
  } else {
    a.lan = location.hostname === originInfo.host ? ORIGIN : (lanName || ORIGIN);
    const self = pcs.find(p => p.self);
    if (self?.token) {
      try {
        const info = await (await fetchT(ORIGIN + '/api/remote', { headers: { 'X-Token': self.token } }, 15000)).json();
        if (info.running && info.url) a.remote = info.url;
      } catch {}
    }
  }
  store.set('alt', a);
}
// the app was left open and the iPhone moved (left home, Tailscale switched off…): check when it comes back
document.addEventListener('visibilitychange', async () => {
  if (document.hidden || !originInfo) return;
  try { await fetchT(ORIGIN + '/api/info', {}, FALLBACK_MS); fallbackLocked = false; }
  catch { goToOtherAddress(); }
});

// Opened by IP (from the QR): if the mDNS name works, continue there so the home-screen icon survives IP changes.
async function moveToStableHost(token) {
  // ?stay=1 keeps the IP address (diagnostics / networks that block *.local names)
  if (navigator.standalone || !originInfo.host || location.hostname === originInfo.host
      || STAY || /\.ts\.net$/i.test(location.hostname) || /^100\./.test(location.hostname)) return false;
  const stable = `http://${originInfo.host}:${originInfo.port}`;
  try {
    const r = await fetchT(stable + '/api/info', {}, 1500);
    if (!r.ok || (await r.json()).id !== originInfo.id) return false;
  } catch { return false; }
  location.replace(stable + '/?t=' + encodeURIComponent(token));
  return true;
}

async function loadPeers() {
  const self = pcs.find(p => p.self);
  if (!self?.token) { renderDevices(); return; }
  try {
    const r = await fetchT(ORIGIN + '/api/peers', { headers: { 'X-Token': self.token } });
    if (r.status === 401) { saveToken(self.id, null); self.token = null; select(self); return; }
    const list = await r.json();
    const t = tokens();
    const next = [self];
    for (const p of list) if (!p.self && p.url) next.push({ id: p.id, name: p.name, url: p.url, token: t[p.id] || null, self: false });
    pcs = next;
    if (current && !pcs.some(p => p.id === current.id)) select(self);
  } catch {}
  renderDevices();
}

function renderDevices() {
  const box = $('#devices');
  $('#devicesLabel').hidden = pcs.length < 2 && !!pcs[0]?.token;
  box.innerHTML = '';
  for (const p of pcs) {
    const b = el(`<button class="chip${current && p.id === current.id ? ' sel' : ''}" role="option" type="button"
        aria-selected="${current && p.id === current.id}">
      <span class="ic">${svg(p.token ? ICONS.pc : ICONS.lock, 18)}</span>
      <span><span class="nm">${esc(p.name)}</span>
      <span class="st${p.token ? '' : ' lock'}">${p.token ? (p.self ? 'Este PC' : 'Vinculado') : 'Toca para vincular'}</span></span></button>`);
    b.onclick = () => select(p);
    box.appendChild(b);
  }
}

function select(pc, quiet) {
  if (!pc.token) {
    openPair(pc, () => select(pc));
    if (pc.self) { $('#app').hidden = true; $('#needPair').hidden = false; setStatus(pc, 'Sin vincular'); }
    return;
  }
  current = pc;
  store.set('selected', pc.id);
  $('#app').hidden = false; $('#appNav').hidden = false; $('#needPair').hidden = true;
  $('#dropTitle').textContent = 'Enviar a ' + pc.name;
  renderDevices();
  setStatus(pc);
  lastJson = '';
  refresh(true);
  audio = null; $('#audioCard').hidden = true; loadAudio();
  media = null; mediaArt = ''; $('#mediaCard').hidden = true; loadMedia();
  $('#controlCard').hidden = true; loadControl();
  actionsEditing = false; startApps = null; $('#actionsCard').hidden = true; loadActions();
  statusPc = null; $('#statusCard').hidden = true; loadStatus();
  if (!quiet) toast('Enviando a ' + pc.name);
}

function setStatus(pc, text) {
  if (!pc) { $('#connText').textContent = text || 'Sin conexión con el PC'; $('#dot').classList.add('off'); return; }
  $('#connText').innerHTML = text ? esc(text) : 'Conectado a <b>' + esc(pc.name) + '</b>';
  $('#dot').classList.toggle('off', !!text);
}

// authenticated request to the selected PC
async function api(path, opts = {}) {
  const pc = current;
  const r = await fetchT(pc.url + path, { ...opts, headers: { ...(opts.headers || {}), 'X-Token': pc.token } }, opts.timeout || 6000);
  if (r.status === 401) { saveToken(pc.id, null); pc.token = null; renderDevices(); select(pc); throw new Error('unauthorized'); }
  return r;
}
const fileUrl = (name, view) => `${current.url}/files/${encodeURIComponent(name)}?t=${encodeURIComponent(current.token)}${view ? '&view=1' : ''}`;

// ---------- pairing sheet ----------
let pairTarget = null, pairDone = null;
function openPair(pc, done) {
  pairTarget = pc; pairDone = done;
  $('#pairTitle').textContent = 'Vincular con ' + pc.name;
  $('#pairErr').textContent = '';
  $('#pairCode').value = '';
  $('#pairCancel').hidden = pc.self && !pcs.some(p => p.token);
  $('#sheet').hidden = false;
  setTimeout(() => $('#pairCode').focus(), 50);
}
function closePair() { $('#sheet').hidden = true; pairTarget = null; }
$('#pairCancel').onclick = closePair;
$('#needPairBtn').onclick = () => openPair(pcs.find(p => p.self), () => select(pcs.find(p => p.self)));
$('#pairCode').oninput = e => { e.target.value = e.target.value.replace(/\D/g, '').slice(0, 6); if (e.target.value.length === 6) $('#pairForm').requestSubmit(); };
$('#pairForm').onsubmit = async e => {
  e.preventDefault();
  const code = $('#pairCode').value;
  if (code.length !== 6 || !pairTarget) return;
  $('#pairOk').disabled = true; $('#pairErr').textContent = '';
  try {
    const r = await fetchT(pairTarget.url + '/api/pair', { method: 'POST', headers: { 'Content-Type': 'application/json' },
                                                          body: JSON.stringify({ code, device: DEVICE }) });
    if (!r.ok) { $('#pairErr').textContent = 'Código incorrecto o caducado. Mira el código actual en el PC.'; $('#pairCode').select(); return; }
    const { token } = await r.json();
    pairTarget.token = token;
    saveToken(pairTarget.id, token);
    const done = pairDone;
    closePair();
    toast('Vinculado');
    if (pairTarget?.self || pcs.find(p => p.self)?.token === token) location.replace('/?t=' + encodeURIComponent(token));
    else done?.();
  } catch { $('#pairErr').textContent = 'No se puede conectar con ese PC.'; }
  finally { $('#pairOk').disabled = false; }
};

// ---------- install hint ----------
function showInstallHint() {
  const ios = /iPhone|iPad|iPod/.test(navigator.userAgent) || (navigator.platform === 'MacIntel' && navigator.maxTouchPoints > 1);
  const android = /Android/i.test(navigator.userAgent);
  const embeddedAndroid = !!window.AirPlayWinAndroid;
  $('#installCard').hidden = embeddedAndroid || !((ios && !navigator.standalone) || (android && !window.matchMedia('(display-mode: standalone)').matches)) || store.get('installDismissed', false);
  const copy = $('#installCard').querySelector('.install p');
  if (android) copy.innerHTML = 'Abre el menú de Chrome y toca <b>Instalar aplicación</b> o <b>Añadir a pantalla de inicio</b> para tener AirPlayWin a mano.';
}
$('#installClose').onclick = () => { store.set('installDismissed', true); $('#installCard').hidden = true; };
