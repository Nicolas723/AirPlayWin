// Classic script: shares the global scope with the other /app/js files; load order is set in index.html.

// ---------- shell: tabs Inicio · Control · Archivos · Más, '#' routes, pinned quick actions, «Más» with search ----------
// Routes: #inicio, #control, #archivos, #mas and #<tab>/<id> while a screen or sheet is open (#mas/<id> for the
// screens shown inside Más). Opening any full-screen view or sheet adds a history entry, so back (Android,
// browser, swipe) closes it; closing it with its own button goes back too. The tabs are mounted once.
const TABS = { inicio: ['Inicio', 'house'], control: ['Control', 'cursor-click'], archivos: ['Archivos', 'folder-simple'], mas: ['Más', 'dots-three'] };
const DETAILS = {   // features shown as a screen inside Más
  'pc-audio': () => loadAudio(),
  status: () => loadStatus(),
};
const OVERLAYS = CATALOG.filter(e => e.overlay).map(e => ({ id: e.id, el: e.overlay, closer: e.closer }))
  .concat([{ id: 'clip-setup', el: '#clipSheet', closer: '#clipSheetClose' }]);
const entryById = id => CATALOG.find(e => e.id === id);

let route = { tab: 'inicio', sub: null };
let shellControl = null;            // /api/info.control of the selected PC; null while unknown
let pins = DEFAULT_PINS.slice();    // pinned ids of the selected PC
let pinEditing = false;
let detailFrom = 'mas';             // tab a Más screen was opened from (its back button names it)
const tabScroll = {};

function parseRoute(hash) {
  const m = /^#(inicio|control|archivos|mas)(?:\/([a-z0-9-]+))?$/.exec(hash || '');
  return m ? { tab: m[1], sub: m[2] || null } : null;
}
const routeHash = r => '#' + r.tab + (r.sub ? '/' + r.sub : '');

function applyRoute() {
  const { tab, sub } = route;
  document.querySelectorAll('[data-tab-page]').forEach(p => { p.hidden = p.dataset.tabPage !== tab; });
  document.querySelectorAll('#appNav [data-tab]').forEach(b => {
    if (b.dataset.tab === tab) b.setAttribute('aria-current', 'page'); else b.removeAttribute('aria-current');
  });
  store.set('tab', tab);
  if (tab === 'archivos' && shellControl) loadCaptures(true);
  // back left a screen or sheet: close it
  for (const o of OVERLAYS) if (o.id !== sub && !$(o.el).hidden) $(o.closer).click();
  const detail = tab === 'mas' && DETAILS[sub] ? sub : null;
  $('#masList').hidden = !!detail;
  $('#masDetail').hidden = !detail;
  document.querySelectorAll('#masDetail [data-detail]').forEach(c => c.classList.toggle('shown', c.dataset.detail === detail));
  $('#masDetailEmpty').hidden = true;
  if (detail) {
    $('#masBack').innerHTML = icon('caret-left', 20) + esc(TABS[detailFrom]?.[0] || 'Más');
    const card = $(`#masDetail [data-detail="${detail}"]`);
    Promise.resolve(DETAILS[detail]()).catch(() => {}).finally(() => {
      if (route.sub === detail) $('#masDetailEmpty').hidden = !card.hidden;
    });
  }
}
function navigate(next, push) {
  route = next;
  history[push ? 'pushState' : 'replaceState'](null, '', routeHash(next));
  applyRoute();
}
// push: a catalog entry leading to another tab adds a history entry, so back returns where it came from;
// the tab bar itself replaces (back doesn't cycle through tabs)
function setTab(tab, push = false) {
  if (route.tab === tab && !route.sub) { window.scrollTo(0, 0); return; }
  tabScroll[route.tab] = window.scrollY;
  navigate({ tab, sub: null }, push);
  window.scrollTo(0, tabScroll[tab] || 0);
}
function openDetail(id) {
  tabScroll[route.tab] = window.scrollY;
  detailFrom = route.tab;
  navigate({ tab: 'mas', sub: id }, true);   // pushed on top of the screen it was opened from
  window.scrollTo(0, 0);
}
window.addEventListener('popstate', () => {
  const next = parseRoute(location.hash);
  if (!next) return;
  // forward onto a screen that is already closed: stay on its tab
  const o = OVERLAYS.find(x => x.id === next.sub);
  if (next.sub && !DETAILS[next.sub] && (!o || $(o.el).hidden)) { next.sub = null; history.replaceState(null, '', routeHash(next)); }
  const tabChanged = next.tab !== route.tab;
  if (tabChanged) tabScroll[route.tab] = window.scrollY;
  route = next;
  applyRoute();
  if (tabChanged) window.scrollTo(0, tabScroll[next.tab] || 0);
});
// every full-screen view and sheet gets a history entry while it is open, however it was opened
for (const o of OVERLAYS) {
  const el = $(o.el);
  new MutationObserver(() => {
    if (!el.hidden && route.sub !== o.id) {
      route = { tab: route.tab, sub: o.id };
      history.pushState(null, '', routeHash(route));
    } else if (el.hidden && route.sub === o.id) history.back();
  }).observe(el, { attributes: true, attributeFilter: ['hidden'] });
}

// ---------- availability: control switched off on the PC, older PC without /api/quick ----------
function unavailable(e) {
  if (e.requiresControl && shellControl === false) return 'Desactivado en el PC';
  if (e.quick && quickStatus === 'old') return 'Actualiza AirPlayWin en ese PC';
  if (e.id === 'mic' && quickStatus === 'ok' && quickSnap?.micAvailable === false) return 'Sin micrófono';
  return null;
}
const UNAVAILABLE_TOAST = {
  'Desactivado en el PC': () => 'El control está desactivado en los ajustes de ' + current.name,
  'Actualiza AirPlayWin en ese PC': () => 'Actualiza AirPlayWin en ' + current.name + ' para usarlo',
  'Sin micrófono': () => 'No hay ningún micrófono en ' + current.name,
};
const ctx = {
  quick: id => runQuick(id),
  go(tab, sel, emptyMsg) {
    setTab(tab, tab !== route.tab);
    const target = sel && $(sel);
    if (target && !target.hidden) target.scrollIntoView({ block: 'start' });
    else if (sel && emptyMsg) toast(emptyMsg);
  },
  detail: id => openDetail(id),
};
function runEntry(e) {
  if (!e || !current?.token) return;
  const why = unavailable(e);
  if (why) { toast(UNAVAILABLE_TOAST[why]()); return; }
  try { e.run(ctx); } catch { toast('No se pudo abrir'); }
}

// Rebuilds a list in place and puts the focus back on the same tile / row / button if it was inside.
function rebuild(box, html) {
  const a = document.activeElement;
  let key = null, part = null;
  const item = a && box.contains(a) ? a.closest('[data-pin],[data-entry]') : null;
  if (item) {
    key = item.dataset.pin ? `[data-pin="${item.dataset.pin}"]` : `[data-entry="${item.dataset.entry}"]`;
    if (a !== item) part = a.dataset.move ? `[data-move="${a.dataset.move}"]` : a.hasAttribute('data-remove') ? '[data-remove]'
      : a.classList.contains('mas-star') ? '.mas-star' : a.classList.contains('mas-open') ? '.mas-open' : null;
  }
  box.innerHTML = html;
  if (!key) return;
  const again = box.querySelector(key);
  if (!again) return;
  let target = part ? again.querySelector(part) : again;
  if (!target || target.disabled) target = again.matches('button') ? again : again.querySelector('button:not([disabled])');
  target?.focus({ preventScroll: true });
}

// ---------- pins (per device and per PC) ----------
const PINNABLE = new Set(CATALOG.filter(e => e.pinnable).map(e => e.id));
function loadPinsFor(pc) {
  try { pins = loadPins(localStorage, pc.id, PINNABLE, DEFAULT_PINS); } catch { pins = DEFAULT_PINS.slice(); }
}
function setPins(next) {
  pins = next;
  try { if (current) savePins(localStorage, current.id, pins); }
  catch { toast('No se pudo guardar en este dispositivo (¿navegación privada?)'); }
  renderShell();
}

function tileHtml(e, i) {
  const why = unavailable(e);
  if (pinEditing) {
    return `<div class="qtile edit" data-pin="${e.id}">
      <span class="qhead"><span class="qicon">${icon(e.icon, 22)}</span><span class="qname">${esc(e.title)}</span></span>
      <span class="qedit">
        <button class="icon-btn" type="button" data-move="-1" aria-label="Mover ${esc(e.title)} antes"${i === 0 ? ' disabled' : ''}>${icon('caret-left', 20)}</button>
        <button class="icon-btn" type="button" data-move="1" aria-label="Mover ${esc(e.title)} después"${i === pins.length - 1 ? ' disabled' : ''}>${icon('caret-right', 20)}</button>
        <button class="icon-btn" type="button" data-remove aria-label="Quitar ${esc(e.title)} de Inicio">${icon('x', 20)}</button>
      </span></div>`;
  }
  const known = quickStatus === 'ok' && !!quickSnap;
  const state = why || (e.state ? (known ? e.state(quickSnap) : '…') : (e.hint || ''));
  const active = !why && known && e.active ? e.active(quickSnap) : false;
  const ic = !why && known && e.iconFor ? e.iconFor(quickSnap) : e.icon;
  let attrs = '';
  if (e.kind === 'toggle' && known && !why) {
    attrs += ` aria-pressed="${active}"`;
    if (known) attrs += ` aria-label="${esc(e.title + ' ' + state.toLowerCase())}"`;
  }
  if (why) attrs += ` aria-disabled="true"`;
  return `<button class="qtile${active ? ' on' : ''}${why ? ' off' : ''}" type="button" data-pin="${e.id}"${attrs}>
    <span class="qicon">${icon(ic, 28)}</span>
    <span class="qtext"><span class="qname">${esc(e.title)}</span><span class="qstate">${esc(state)}</span></span></button>`;
}
function renderPins() {
  const list = pins.map(entryById).filter(Boolean);
  const grid = $('#pinGrid');
  grid.classList.toggle('editing', pinEditing);
  rebuild(grid, list.map(tileHtml).join(''));
  $('#pinEmpty').hidden = list.length > 0;
  $('#pinEdit').hidden = !list.length && !pinEditing;
  $('#pinEdit').textContent = pinEditing ? 'Listo' : 'Editar';
  $('#pinEdit').setAttribute('aria-pressed', String(pinEditing));
}
$('#pinGrid').addEventListener('click', ev => {
  const tile = ev.target.closest('[data-pin]');
  if (!tile) return;
  const id = tile.dataset.pin;
  if (pinEditing) {
    const b = ev.target.closest('button');
    if (!b || b.disabled) return;
    if (b.hasAttribute('data-remove')) setPins(togglePin(pins, id));
    else if (b.dataset.move) setPins(movePin(pins, id, +b.dataset.move));
    return;
  }
  runEntry(entryById(id));
});
$('#pinEdit').onclick = () => { pinEditing = !pinEditing; renderPins(); };
$('#pinAdd').innerHTML = icon('plus', 20) + 'Añadir';
$('#pinAdd').setAttribute('aria-label', 'Añadir a Inicio');
$('#pinAdd').onclick = () => { pinEditing = false; renderPins(); setTab('mas', true); $('#masSearch').focus(); };

// ---------- Más: search + every feature by section ----------
const visibleEntries = () => CATALOG.filter(e => !(e.requiresControl && shellControl === false));
function rowHtml(e) {
  const why = unavailable(e), pinned = pins.includes(e.id);
  // toggles show their current state in front of the description («Activado · Que el PC no se suspenda…»)
  const known = e.kind === 'toggle' && e.state && quickStatus === 'ok' && !!quickSnap;
  const sub = why || (known ? e.state(quickSnap) + ' · ' + e.subtitle : e.subtitle);
  const pressed = known && !why && e.active ? ` aria-pressed="${e.active(quickSnap)}"` : '';
  const star = e.pinnable
    ? `<button class="mas-star${pinned ? ' on' : ''}" type="button" aria-pressed="${pinned}"
        aria-label="${esc(pinned ? `Quitar ${e.title} de Inicio` : `Fijar ${e.title} en Inicio`)}">${icon(pinned ? 'star-fill' : 'star', 22)}</button>`
    : '';
  return `<div class="mrow${why ? ' off' : ''}" data-entry="${e.id}">
    <button class="mas-open" type="button"${why ? ' aria-disabled="true"' : pressed}><span class="ibox">${icon(e.icon, 20)}</span>
      <span class="txt"><span class="tt">${esc(e.title)}</span><span class="st">${esc(sub)}</span></span></button>${star}</div>`;
}
function renderMasAll() {
  const vis = visibleEntries();
  let html = '';
  for (const [key, label] of Object.entries(SECTIONS)) {
    const list = vis.filter(e => e.section === key);
    if (list.length) html += `<h3 class="msec">${esc(label)}</h3><div class="mlist">${list.map(rowHtml).join('')}</div>`;
  }
  rebuild($('#masAll'), html);
}
function renderMasResults() {
  const q = $('#masSearch').value;
  const on = !!q.trim();
  $('#masClear').hidden = !q;
  $('#masFound').hidden = !on;
  if (!on) { rebuild($('#masResults'), ''); return; }
  const found = searchCatalog(visibleEntries(), q);
  $('#masCount').textContent = !found.length ? 'Sin resultados' : found.length === 1 ? '1 resultado' : found.length + ' resultados';
  rebuild($('#masResults'), found.map(rowHtml).join(''));
  $('#masResults').hidden = !found.length;
}
$('#masList').addEventListener('click', ev => {
  const row = ev.target.closest('[data-entry]');
  if (!row) return;
  const id = row.dataset.entry;
  if (ev.target.closest('.mas-star')) setPins(togglePin(pins, id));   // rebuild() keeps the focus on the star
  else if (ev.target.closest('.mas-open')) runEntry(entryById(id));
});
$('.search-ic').innerHTML = icon('magnifying-glass', 20);
$('#masClear').innerHTML = icon('x', 20);
$('#masSearch').addEventListener('input', renderMasResults);
$('#masSearch').addEventListener('keydown', ev => {
  if (ev.key !== 'Enter') return;
  ev.preventDefault();
  const first = $('#masResults [data-entry]');
  if (first) runEntry(entryById(first.dataset.entry));
});
$('#masClear').onclick = () => { $('#masSearch').value = ''; renderMasResults(); $('#masSearch').focus(); };
$('#masBack').onclick = () => { if (route.sub) history.back(); else navigate({ tab: 'mas', sub: null }, false); };

// ---------- state from the PC ----------
function renderShell() {
  renderPins();
  renderMasAll();
  renderMasResults();
  $('#controlOff').hidden = shellControl !== false;
  $('#captures').hidden = shellControl !== true || capUnavailable;   // captures and the PC explorer need control
  $('#openFiles').hidden = shellControl !== true;
}
function shellSetControl(allowed) {
  if (shellControl === allowed) return;
  shellControl = allowed;
  renderShell();
}
function shellPcChanged() {
  shellControl = null;
  quickSnap = null;
  quickStatus = 'loading';
  capJson = '';
  capLastCheck = 0;
  capUnavailable = false;
  $('#capList').innerHTML = '';
  pinEditing = false;
  loadPinsFor(current);
  renderShell();
  loadQuick(current);
}

// ---------- start ----------
for (const [tab, [label, ic]] of Object.entries(TABS)) {
  const b = $(`#appNav [data-tab="${tab}"]`);
  b.innerHTML = `<span class="pill">${icon(ic, 24)}</span>${esc(label)}`;
  b.onclick = () => setTab(tab);
}
{
  const start = parseRoute(location.hash);
  const saved = store.get('tab', 'inicio');
  route = { tab: start ? start.tab : (TABS[saved] ? saved : 'inicio'), sub: null };   // a screen isn't reopened on load
  history.replaceState(null, '', routeHash(route));
  applyRoute();
  renderShell();
}
setInterval(() => { if (!document.hidden && route.tab === 'inicio' && current?.token) loadQuick(); }, 10000);
document.addEventListener('visibilitychange', () => {
  if (!document.hidden) { loadPeers(); refresh(true); loadAudio(); loadMedia(); loadStatus(); loadQuick(); if (current?.token) loadControl(); }
});
boot();
