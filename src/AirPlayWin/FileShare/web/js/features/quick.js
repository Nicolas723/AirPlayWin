// Classic script: shares the global scope with the other /app/js files; load order is set in index.html.

// ---------- one-tap quick actions (/api/quick): sound, mic, keep awake, 30 s clip, screenshot, lock ----------
let quickSnap = null;          // last {soundMuted, micAvailable, micMuted, awake, clip} of the selected PC
let quickStatus = 'loading';   // loading | ok | old (PC without /api/quick) | disabled (control off) | error

function setQuick(status, snap) {
  // a poll with nothing new must not rebuild the tiles (it would drop the focus)
  if (status === quickStatus && JSON.stringify(snap) === JSON.stringify(quickSnap)) return;
  quickStatus = status;
  quickSnap = snap;
  renderShell();
}

// Returns the PC's QuickSnapshot, or null when it has none (404: an older AirPlayWin; 403: control off).
async function loadQuick(pc = current) {
  if (!pc?.token || pc !== current) return null;
  try {
    const r = await api('/api/quick');
    if (pc !== current) return null;
    if (r.status === 404) { setQuick('old', null); return null; }
    if (r.status === 403) { setQuick('disabled', null); shellSetControl(false); return null; }
    if (!r.ok) throw new Error(r.status);
    const q = await r.json();
    if (pc !== current) return null;
    setQuick('ok', q);
    // control switched back on in the PC's settings: everything that was «Desactivado en el PC» comes back
    if (shellControl === false) loadControl();
    shellSetControl(true);
    return q;
  } catch (e) {
    if (e?.message !== 'unauthorized' && pc === current && quickStatus === 'loading') setQuick('error', null);
    return quickSnap;
  }
}

const QUICK_DONE = {
  screenshot: () => 'Captura guardada en ' + current.name,
  lock: () => current.name + ' bloqueado',
  // only asked: the Game Bar may still not record (desktop, Explorer, on battery...); the PC's Activity and the
  // «Clip guardado» notification say when the clip is really saved
  clip: () => 'Pedido a la Game Bar de ' + current.name + '…',
};
// toggles (Sonido, Micrófono, Mantener despierto): say the new state, also when used from «Más»
function toggleDoneText(id, snap) {
  const e = CATALOG.find(x => x.id === id);
  return e && e.kind === 'toggle' && e.state && snap ? e.title + ': ' + e.state(snap).toLowerCase() : null;
}

async function runQuick(id) {
  if (!current?.token) return null;
  if (id === 'lock' && quickStatus === 'old') return lockWithPower();   // older PC: lock through /api/power
  buzz();
  try {
    const r = await api('/api/quick', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ id }) });
    if (r.status === 403) { shellSetControl(false); toast('El control del PC está desactivado en los ajustes del PC'); return null; }
    if (r.status === 404) {
      setQuick('old', null);
      if (id === 'lock') return lockWithPower();
      toast('Actualiza AirPlayWin en ese PC');
      return null;
    }
    if (!r.ok) throw new Error(r.status);
    const res = await r.json();
    if (res.state) setQuick('ok', res.state);
    if (!res.ok) {
      if (res.message === 'needs-setup') openClipSetup();
      else if (res.message === 'no-mic') toast('No hay ningún micrófono en ' + current.name);
      else if (res.message === 'keys-failed') toast('No se pudo pedir el clip a la Game Bar de ' + current.name);
      else toast('No se pudo completar');
    } else if (QUICK_DONE[id]) {
      toast(QUICK_DONE[id]());
      if (id === 'screenshot' || id === 'clip') capLastCheck = 0;   // show the new capture on the next refresh
    }
    else { const t = toggleDoneText(id, res.state); if (t) toast(t); }
    return res;
  } catch (e) {
    if (e?.message !== 'unauthorized') toast('No se pudo completar');
    return null;
  }
}

async function lockWithPower() {
  try { await powerPost({ action: 'lock', minutes: 0 }); toast(QUICK_DONE.lock()); }
  catch (e) { if (!['unauthorized', 'disabled'].includes(e.message)) toast('No se pudo bloquear'); }
  return null;
}

// Game Bar without background recording (or no Game Bar): offer its settings on the PC
function openClipSetup() {
  $('#clipSheetTitle').textContent = 'Activa los clips en ' + current.name;
  $('#clipSheet').hidden = false;
}
function closeClipSetup() { $('#clipSheet').hidden = true; }
$('#clipSheetClose').onclick = closeClipSetup;
$('#clipSheet').onclick = e => { if (e.target.id === 'clipSheet') closeClipSetup(); };
$('#clipSettingsBtn').onclick = async () => {
  const btn = $('#clipSettingsBtn');
  btn.disabled = true;
  try {
    const r = await api('/api/quick', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ id: 'clip-settings' }) });
    if (r.status === 403) { toast('El control del PC está desactivado en los ajustes del PC'); return; }
    if (!r.ok) throw new Error(r.status);
    toast('Ajustes de captura abiertos en ' + current.name);
    closeClipSetup();
  } catch (e) { if (e?.message !== 'unauthorized') toast('No se pudieron abrir los ajustes'); }
  finally { btn.disabled = false; }
};
