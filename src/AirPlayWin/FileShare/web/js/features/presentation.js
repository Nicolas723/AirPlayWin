// Classic script: shares the global scope with the other /app/js files; load order is set in index.html.

// ---------- presentation remote (PowerPoint, Google Slides, Keynote web, PDF viewers) ----------
let presStart = 0, presTick = 0;
async function sendKeys(msgs) {
  try {
    const r = await api('/api/input', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(msgs) });
    if (r.status === 403) toast('El control del PC está desactivado en los ajustes del PC');
    else if (!r.ok) throw 0;
  } catch (e) { if (e?.message !== 'unauthorized') toast('No se pudo enviar'); }
}
function buzz() { try { navigator.vibrate?.(15); } catch {} }
function presTimerText() {
  const s = presStart ? Math.floor((Date.now() - presStart) / 1000) : 0;
  $('#presTimer').textContent = Math.floor(s / 60) + ':' + String(s % 60).padStart(2, '0');
}
$('#presPrev').innerHTML = svg('<path d="M15 18 9 12l6-6"/>', 34, 2.4) + 'Anterior';
$('#presNext').innerHTML = svg('<path d="m9 18 6-6-6-6"/>', 44, 2.4) + 'Siguiente';
$('#presPrev').onclick = () => { buzz(); sendKeys({ t: 'key', k: 'left' }); };
$('#presNext').onclick = () => { buzz(); sendKeys({ t: 'key', k: 'right' }); };
const PRES = [
  ['Empezar', '<path d="M7 4.5v15l13-7.5z"/>', { t: 'key', k: 'f5' }, true],
  ['Desde aquí', '<path d="M4 5v14M9 4.5v15l11-7.5z"/>', { t: 'key', k: 'f5', m: ['shift'] }, true],
  ['Negro', '<rect x="4" y="5" width="16" height="14" rx="2" fill="currentColor"/>', { t: 'key', k: 'b' }],
  ['Salir', '<path d="M18 6 6 18M6 6l12 12"/>', { t: 'key', k: 'esc' }],
];
for (const [label, icon, key, starts] of PRES) {
  const b = el(`<button type="button">${svg(icon, 20)}${esc(label)}</button>`);
  b.onclick = () => { buzz(); sendKeys(key); if (starts) { presStart = Date.now(); presTimerText(); } };
  $('#presRow').appendChild(b);
}
$('#presTimer').onclick = () => { presStart = Date.now(); presTimerText(); };
function openPresent() {
  if (!current?.token) return;
  $('#presTitle').textContent = 'Presentación · ' + current.name;
  $('#present').hidden = false;
  document.body.style.overflow = 'hidden';
  presTimerText();
  clearInterval(presTick); presTick = setInterval(presTimerText, 1000);
}
$('#presClose').onclick = () => { $('#present').hidden = true; document.body.style.overflow = ''; clearInterval(presTick); };
$('#ctlGrid').appendChild(el('<button class="btn secondary" id="openPresent" type="button"></button>'));
$('#openPresent').innerHTML = svg('<rect x="3" y="4" width="18" height="12" rx="2"/><path d="M12 16v4M8 20h8M10 8l4 2-4 2z"/>', 20) + 'Presentación';
$('#openPresent').onclick = openPresent;
