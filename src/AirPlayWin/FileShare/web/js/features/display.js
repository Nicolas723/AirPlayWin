// Classic script: shares the global scope with the other /app/js files; load order is set in index.html.

// ---------- brightness (DDC/CI) + warm filter ----------
const dispTimers = {};
async function displayPost(body) {
  const r = await api('/api/display', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(body) });
  if (!r.ok) { const e = await r.json().catch(() => ({})); throw new Error(e.error || 'No se pudo'); }
  return r.json();
}
function throttled(key, fn) { clearTimeout(dispTimers[key]); dispTimers[key] = setTimeout(fn, 150); }
async function openDisplay() {
  if (!current?.token) return;
  $('#dispTitle').textContent = 'Brillo · ' + current.name;
  $('#displaySheet').hidden = false;
  const box = $('#dispList');
  box.innerHTML = '<div class="skeleton"></div><div class="skeleton"></div>';
  try {
    const r = await api('/api/display');
    if (r.status === 403) { box.innerHTML = '<p class="hint">El control del PC está desactivado en los ajustes del PC.</p>'; return; }
    const d = await r.json();
    box.innerHTML = '';
    for (const m of d.monitors) {
      const ok = m.brightness != null;
      const row = el(`<div class="dsl${ok ? '' : ' off'}"><div class="row-top"><span>${esc(m.name)}</span><span>${ok ? m.brightness + '%' : 'no compatible'}</span></div>
        <input type="range" min="0" max="100" step="5" value="${ok ? m.brightness : 0}" ${ok ? '' : 'disabled'} aria-label="Brillo de ${esc(m.name)}"></div>`);
      const input = row.querySelector('input'), pct = row.querySelector('.row-top span:last-child');
      input.oninput = () => {
        pct.textContent = input.value + '%';
        throttled('m' + m.i, () => displayPost({ index: m.i, brightness: +input.value }).catch(e => toast(e.message)));
      };
      box.appendChild(row);
    }
    if (!d.monitors.some(m => m.brightness != null))
      box.appendChild(el('<p class="hint" style="margin:6px 0 0">Ningún monitor permite cambiar el brillo desde el PC (DDC/CI). Algunos lo traen desactivado en su menú.</p>'));
    $('#warmRange').value = d.warm; $('#warmPct').textContent = d.warm + '%';
  } catch (e) { if (e?.message !== 'unauthorized') box.innerHTML = '<p class="hint">No se pudo cargar.</p>'; }
}
$('#warmRange').oninput = () => {
  const v = +$('#warmRange').value;
  $('#warmPct').textContent = v + '%';
  throttled('warm', () => displayPost({ warm: v }).catch(e => toast(e.message)));
};
$('#nightLightBtn').onclick = () => displayPost({ nightLightSettings: true }).then(() => toast('Abierta en el PC')).catch(e => toast(e.message));
$('#dispClose').onclick = () => { $('#displaySheet').hidden = true; };
$('#displaySheet').onclick = e => { if (e.target.id === 'displaySheet') $('#displaySheet').hidden = true; };
