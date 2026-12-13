// Classic script: shares the global scope with the other /app/js files; load order is set in index.html.

// ---------- power: lock / sleep / screen off / restart / shut down, now or timed ----------
const WHEN = [['Ahora', 0], ['15 min', 15], ['30 min', 30], ['1 h', 60], ['2 h', 120]];
const POWER = [
  ['lock', 'Bloquear', '<rect x="5" y="11" width="14" height="10" rx="2"/><path d="M8 11V8a4 4 0 0 1 8 0v3"/>', false],
  ['screenoff', 'Apagar pantalla', '<rect x="3" y="4" width="18" height="12" rx="2"/><path d="M8 20h8M12 16v4M3 4l18 12"/>', false],
  ['sleep', 'Suspender', '<path d="M21 12.8A9 9 0 1 1 11.2 3a7 7 0 0 0 9.8 9.8z"/>', true],
  ['restart', 'Reiniciar', '<path d="M3 12a9 9 0 1 0 3-6.7L3 8"/><path d="M3 3v5h5"/>', true],
  ['shutdown', 'Apagar', '<path d="M12 2v10"/><path d="M18.4 6.6a9 9 0 1 1-12.8 0"/>', true],
];
const POWER_DONE = { lock: 'bloqueado', screenoff: 'con la pantalla apagada', sleep: 'suspendido', restart: 'reiniciándose', shutdown: 'apagándose' };
let powerWhen = 0, powerState = null;
for (const [label, min] of WHEN) {
  const b = el(`<button type="button" role="radio" aria-checked="${min === 0}">${label}</button>`);
  b.onclick = () => { powerWhen = min; renderPower(); };
  $('#powerWhen').appendChild(b);
}
for (const [action, label, icon, timed] of POWER) {
  const b = el(`<button type="button" data-action="${action}" class="${action === 'shutdown' ? 'danger' : ''}">${svg(icon, 24)}${esc(label)}</button>`);
  b.dataset.timed = timed;
  b.onclick = () => powerAction(action, label);
  $('#powerGrid').appendChild(b);
}
function renderPower() {
  [...$('#powerWhen').children].forEach((b, i) => b.setAttribute('aria-checked', WHEN[i][1] === powerWhen));
  for (const b of $('#powerGrid').children) b.disabled = powerWhen > 0 && b.dataset.timed !== 'true';
  const sc = powerState?.scheduled;
  $('#powerSched').hidden = !sc;
  if (sc) {
    const name = POWER.find(p => p[0] === sc.action)?.[1] || sc.action;
    const at = new Date(sc.due).toLocaleTimeString('es', { hour: '2-digit', minute: '2-digit' });
    $('#powerSchedText').textContent = `${name} a las ${at}`;
  }
}
async function powerPost(body) {
  const r = await api('/api/power', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(body) });
  if (r.status === 403) { toast('El control del PC está desactivado en los ajustes del PC'); throw new Error('disabled'); }
  if (!r.ok) throw new Error(r.status);
  powerState = await r.json();
  renderPower();
}
async function powerAction(action, label) {
  const timed = powerWhen > 0;
  if (!timed && ['sleep', 'restart', 'shutdown'].includes(action) && !confirm(`¿${label} ${current.name} ahora?`)) return;
  try {
    await powerPost({ action, minutes: powerWhen });
    if (timed) toast(`${label} en ${WHEN.find(w => w[1] === powerWhen)[0]}`);
    else { toast(`${current.name} ${POWER_DONE[action]}`); if (action !== 'lock' && action !== 'screenoff') closePower(); }
  } catch (e) { if (!['unauthorized', 'disabled'].includes(e.message)) toast('No se pudo completar'); }
}
$('#powerCancel').onclick = () => powerPost({ action: 'cancel' }).then(() => toast('Temporizador cancelado')).catch(() => {});
async function openPower() {
  if (!current?.token) return;
  $('#powerTitle').textContent = 'Energía · ' + current.name;
  powerWhen = 0; powerState = null; renderPower();
  $('#powerSheet').hidden = false;
  try { const r = await api('/api/power'); if (r.ok) { powerState = await r.json(); renderPower(); } } catch {}
}
function closePower() { $('#powerSheet').hidden = true; }
$('#powerClose').onclick = closePower;
$('#powerSheet').onclick = e => { if (e.target.id === 'powerSheet') closePower(); };
$('#ctlGrid').appendChild(el('<button class="btn secondary" id="openPower" type="button"></button>'));
$('#openPower').innerHTML = svg('<path d="M12 2v10"/><path d="M18.4 6.6a9 9 0 1 1-12.8 0"/>', 20) + 'Energía';
$('#openPower').onclick = openPower;
