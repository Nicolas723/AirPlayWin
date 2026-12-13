// Classic script: shares the global scope with the other /app/js files; load order is set in index.html.

// ---------- open windows ----------
async function loadWindows() {
  const box = $('#winList');
  try {
    const r = await api('/api/windows');
    if (r.status === 403) { box.innerHTML = '<div class="state"><strong>Control desactivado</strong>Actívalo en los ajustes del PC.</div>'; return; }
    const list = await r.json();
    box.innerHTML = '';
    if (!list.length) { box.innerHTML = '<div class="state"><strong>No hay ventanas abiertas</strong></div>'; return; }
    for (const w of list) {
      const row = el(`<div class="wrow${w.fg ? ' fg' : ''}">
        <div class="av">${esc((w.app || '?').trim().charAt(0).toUpperCase())}</div>
        <button class="meta" type="button"><div class="name">${esc(w.title)}</div><div class="sub">${esc(w.app)}${w.fg ? ' · al frente' : w.min ? ' · minimizada' : ''}</div></button>
        <button class="icon-btn" type="button" data-a="minimize" aria-label="Minimizar">${svg('<path d="M5 18h14"/>', 20)}</button>
        <button class="icon-btn" type="button" data-a="maximize" aria-label="Maximizar">${svg('<rect x="5" y="5" width="14" height="14" rx="2"/>', 18)}</button>
        <button class="icon-btn" type="button" data-a="close" aria-label="Cerrar ventana">${svg('<path d="M18 6 6 18M6 6l12 12"/>', 20)}</button></div>`);
      row.querySelector('.meta').onclick = () => winAct(w, 'focus');
      row.querySelectorAll('[data-a]').forEach(b => b.onclick = () => winAct(w, b.dataset.a));
      box.appendChild(row);
    }
  } catch (e) { if (e?.message !== 'unauthorized') box.innerHTML = '<div class="state"><strong>No se pudo cargar</strong></div>'; }
}
async function winAct(w, action) {
  if (action === 'close' && !confirm(`¿Cerrar «${w.title}»? Si hay cambios sin guardar, la app preguntará en el PC.`)) return;
  buzz();
  try {
    const r = await api('/api/windows', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ id: w.id, action }) });
    if (!r.ok) toast('Esa ventana ya no existe');
    else if (action === 'focus') toast(w.app + ' al frente');
  } catch (e) { if (e?.message !== 'unauthorized') toast('No se pudo'); }
  setTimeout(loadWindows, 400);
}
function openWindows() {
  if (!current?.token) return;
  $('#winTitle').textContent = 'Ventanas · ' + current.name;
  $('#windowsView').hidden = false;
  document.body.style.overflow = 'hidden';
  $('#winList').innerHTML = '<div class="skeleton"></div><div class="skeleton"></div><div class="skeleton"></div>';
  loadWindows();
}
$('#winRefresh').onclick = loadWindows;
$('#winClose').onclick = () => { $('#windowsView').hidden = true; document.body.style.overflow = ''; };
$('#ctlGrid').appendChild(el('<button class="btn secondary" id="openWindows" type="button"></button>'));
$('#openWindows').innerHTML = svg('<rect x="3" y="4" width="13" height="10" rx="2"/><path d="M8 18h11a2 2 0 0 0 2-2V9"/>', 20) + 'Ventanas';
$('#openWindows').onclick = openWindows;
