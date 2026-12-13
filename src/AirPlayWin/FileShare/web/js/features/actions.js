// Classic script: shares the global scope with the other /app/js files; load order is set in index.html.

// ---------- action pad (Stream Deck style) ----------
let actions = [], actionsEditing = false, editIndex = -1, startApps = null;
const KIND_UI = {
  app: ['App', 'Elige una app de la lista o escribe la ruta de un .exe', 'rocket-launch'],
  url: ['Dirección web', 'https://… (también ms-settings: para la Configuración de Windows)', 'globe'],
  folder: ['Carpeta', 'Ruta, por ejemplo C:\\Users\\tú\\Documents o %USERPROFILE%\\Desktop', 'folder'],
  keys: ['Atajo', 'Teclas con +, por ejemplo ctrl+shift+s, win+d, alt+f4, f5', 'keyboard'],
  text: ['Texto', 'Se escribe donde esté el cursor en el PC', 'chat-text'],
  command: ['Comando', 'Se ejecuta con cmd /c en el PC (avanzado)', 'lightning'],
};
// Icons offered in the editor: the emoji-migration targets plus a few from the catalog.
const ACTION_ICONS = ['rocket-launch', 'globe', 'folder', 'keyboard', 'chat-text', 'lightning', 'star', 'download-simple', 'chart-bar',
  'scissors', 'monitor', 'gear', 'calculator', 'play', 'speaker-high', 'microphone', 'camera', 'lock', 'coffee', 'music-notes',
  'presentation-chart', 'clipboard-text', 'film-strip', 'app-window', 'sun', 'power', 'bell', 'house', 'game-controller'];
const isIconName = v => typeof v === 'string' && Object.prototype.hasOwnProperty.call(PHOSPHOR, v);
const cutIcon = v => (v.length === 8 && ACTION_ICONS.find(n => n.length > 8 && n.startsWith(v))) || null;
// Apps, folders and links can show the Windows icon of what they open (the PC extracts it: /api/actions/<id>/icon).
const PC_ICON_KINDS = ['app', 'folder', 'url'];
const AUTO_ICON = 'auto';
// The button shows the Windows icon: "auto", nothing, or an older page's emoji; an icon name picked by hand wins.
function usesPcIcon(a) {
  if (!PC_ICON_KINDS.includes(a.kind)) return false;
  const v = typeof a.icon === 'string' ? a.icon.trim() : '';
  return v === AUTO_ICON || !v || (!isIconName(v) && !cutIcon(v));
}
// Phosphor icon drawn for an action (also when its Windows icon can't be shown): its icon name; the icon of an
// older page's emoji; a name an older PC cut to 8 characters ("chart-ba"); otherwise the icon of its kind.
function actionIcon(a) {
  const v = typeof a.icon === 'string' ? a.icon.trim() : '';
  if (isIconName(v)) return v;
  const full = cutIcon(v);
  if (full) return full;
  const fromEmoji = v && v !== AUTO_ICON ? emojiToIcon(v) : 'star';
  if (fromEmoji !== 'star') return fromEmoji;
  if (a.kind === 'url' && /^ms-settings:/i.test(String(a.target || '').trim())) return 'gear';
  return KIND_UI[a.kind]?.[2] || 'star';
}
// ?v= of the icon URL: changes with what the button opens, so a cached icon of the old target isn't reused
function targetHash(a) {
  let h = 0x811c9dc5;
  for (const c of a.kind + '|' + a.target) { h ^= c.codePointAt(0); h = Math.imul(h, 0x01000193) >>> 0; }
  return h.toString(36);
}
const pcIconUrl = a => `${current.url}/api/actions/${encodeURIComponent(a.id)}/icon?t=${encodeURIComponent(current.token)}&v=${targetHash(a)}`;
const pcIconFailed = new Set();   // URLs that gave no picture (no Windows icon, older PC): not asked again
function actionIconHtml(a) {
  if (usesPcIcon(a) && a.id && current?.token) {
    const url = pcIconUrl(a);
    if (!pcIconFailed.has(url)) return `<img class="pc-icon" src="${esc(url)}" alt="" width="32" height="32" draggable="false">`;
  }
  return icon(actionIcon(a), 28);
}
// A PC with an older AirPlayWin (no /api/quick) shows the icon field as text and keeps 8 characters: send it the
// emoji of the icon when there is one.
const ICON_EMOJI = Object.fromEntries(Object.entries(EMOJI_ICONS).map(([e, n]) => [n, e]));
const forPc = list => quickStatus !== 'old' ? list : list.map(a => {
  const name = a.icon === AUTO_ICON ? actionIcon(a) : a.icon;
  return ICON_EMOJI[name] ? { ...a, icon: ICON_EMOJI[name] } : a;
});
async function loadActions() {
  if (!current?.token) return;
  const pc = current;
  try {
    const r = await api('/api/actions');
    if (!r.ok) throw new Error(r.status);
    const list = await r.json();
    if (pc !== current) return;
    // kept as saved: an emoji from an older page is only turned into an icon when drawn (actionIcon), and the
    // list is saved only when the person edits it (a PC with an older AirPlayWin shows the field as text)
    actions = list;
    $('#actionsCard').hidden = false;
    renderActions();
  } catch (e) { if (e?.message !== 'unauthorized') $('#actionsCard').hidden = true; }
}
function renderActions() {
  const g = $('#actionsGrid');
  g.classList.toggle('editing', actionsEditing);
  g.innerHTML = '';
  actions.forEach((a, i) => {
    const b = el(`<button class="act" type="button"><span class="em">${actionIconHtml(a)}</span><span class="nm">${esc(a.name)}</span>${actionsEditing ? `<span class="ed-mark">${icon('pencil-simple', 14)}</span>` : ''}</button>`);
    const img = b.querySelector('img.pc-icon');
    if (img) img.onerror = () => { pcIconFailed.add(img.getAttribute('src')); img.parentNode.innerHTML = icon(actionIcon(a), 28); };
    b.onclick = () => actionsEditing ? openEditor(i) : runAction(a, b);
    g.appendChild(b);
  });
  const add = el(`<button class="act add" type="button"><span class="em">${icon('plus', 28)}</span><span class="nm">Añadir</span></button>`);
  add.onclick = () => openEditor(-1);
  g.appendChild(add);
  $('#actionsEdit').textContent = actionsEditing ? 'Listo' : 'Editar';
}
async function runAction(a, btn) {
  buzz();
  btn.classList.add('ran'); setTimeout(() => btn.classList.remove('ran'), 400);
  try {
    const r = await api('/api/actions/run', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ id: a.id }) });
    if (r.status === 403) toast('El control del PC está desactivado en los ajustes del PC');
    else if (!r.ok) { const e = await r.json().catch(() => ({})); toast(e.error || 'No se pudo ejecutar'); }
  } catch (e) { if (e?.message !== 'unauthorized') toast('No se pudo ejecutar'); }
}
async function saveActions() {
  const r = await api('/api/actions', { method: 'PUT', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(forPc(actions)) });
  if (!r.ok) throw new Error(r.status);
  actions = await r.json();
  renderActions();
}
function updateKindUi() {
  const k = $('#edKind').value, [label, hint] = KIND_UI[k];
  $('#edTargetLabel').textContent = label;
  $('#edHint').textContent = hint;
  $('#edApps').hidden = k !== 'app';
  // the Windows icon only exists for apps, folders and links
  const auto = $('#edIconGrid [data-icon="auto"]');
  if (auto) auto.hidden = !PC_ICON_KINDS.includes(k);
  if (!PC_ICON_KINDS.includes(k) && $('#edIcon').value === AUTO_ICON) setEditorIcon(KIND_UI[k][2]);
  if (k === 'app') loadStartApps();
}
async function loadStartApps() {
  if (!startApps) {
    $('#edAppList').innerHTML = '<div class="skeleton" style="margin:8px"></div>';
    try { const r = await api('/api/actions/apps'); startApps = r.ok ? await r.json() : []; } catch { startApps = []; }
    if (!Array.isArray(startApps)) startApps = [];
  }
  renderStartApps();
}
function renderStartApps() {
  const q = $('#edAppSearch').value.trim().toLowerCase();
  const list = (startApps || []).filter(a => !q || a.name.toLowerCase().includes(q)).slice(0, 60);
  const box = $('#edAppList');
  box.innerHTML = '';
  for (const a of list) {
    const b = el(`<button type="button">${esc(a.name)}</button>`);
    b.onclick = () => { $('#edTarget').value = a.path; if (!$('#edName').value.trim()) $('#edName').value = a.name; };
    box.appendChild(b);
  }
  if (!list.length) box.innerHTML = '<p class="hint" style="padding:10px 12px;margin:0">Sin resultados</p>';
}
$('#edAppSearch').oninput = renderStartApps;
$('#edKind').onchange = updateKindUi;
function setEditorIcon(name) {
  $('#edIcon').value = name;
  const grid = $('#edIconGrid');
  if (!grid.children.length) {
    const auto = el(`<button type="button" role="radio" class="auto-opt" data-icon="${AUTO_ICON}">${icon('app-window', 24)}<span>Icono del programa (automático)</span></button>`);
    auto.onclick = () => setEditorIcon(AUTO_ICON);
    grid.appendChild(auto);
    for (const n of ACTION_ICONS) {
      const b = el(`<button type="button" role="radio" data-icon="${n}" aria-label="${n}">${icon(n, 24)}</button>`);
      b.onclick = () => setEditorIcon(n);
      grid.appendChild(b);
    }
  }
  for (const b of grid.children) b.setAttribute('aria-checked', String(b.dataset.icon === name));
}
function openEditor(i) {
  editIndex = i;
  const a = i >= 0 ? actions[i] : { name: '', icon: '', kind: 'app', target: '' };
  $('#edTitle').textContent = i >= 0 ? 'Editar acción' : 'Nueva acción';
  $('#edName').value = a.name; setEditorIcon(usesPcIcon(a) ? AUTO_ICON : actionIcon(a)); $('#edKind').value = a.kind; $('#edTarget').value = a.target;
  $('#edAppSearch').value = '';
  $('#edMove').hidden = i < 0;
  updateKindUi();
  $('#actionSheet').hidden = false;
}
function closeEditor() { $('#actionSheet').hidden = true; }
$('#edCancel').onclick = closeEditor;
$('#actionSheet').onclick = e => { if (e.target.id === 'actionSheet') closeEditor(); };
$('#actionForm').onsubmit = async e => {
  e.preventDefault();
  const a = { id: editIndex >= 0 ? actions[editIndex].id : '', name: $('#edName').value.trim(), icon: $('#edIcon').value.trim(),
              kind: $('#edKind').value, target: $('#edTarget').value.trim() };
  if (!a.name || !a.target) { toast('Falta el nombre o el destino'); return; }
  const backup = actions.slice();
  if (editIndex >= 0) actions[editIndex] = a; else actions.push(a);
  try { await saveActions(); closeEditor(); toast('Acción guardada'); }
  catch { actions = backup; toast('No se pudo guardar'); }
};
async function moveAction(delta) {
  const j = editIndex + delta;
  if (j < 0 || j >= actions.length) return;
  [actions[editIndex], actions[j]] = [actions[j], actions[editIndex]];
  editIndex = j;
  try { await saveActions(); } catch { toast('No se pudo guardar'); }
}
$('#edLeft').onclick = () => moveAction(-1);
$('#edRight').onclick = () => moveAction(1);
$('#edDelete').onclick = async () => {
  if (!confirm('¿Borrar «' + actions[editIndex].name + '»?')) return;
  const backup = actions.slice();
  actions.splice(editIndex, 1);
  try { await saveActions(); closeEditor(); } catch { actions = backup; toast('No se pudo borrar'); }
};
$('#actionsEdit').onclick = () => { actionsEditing = !actionsEditing; renderActions(); };
