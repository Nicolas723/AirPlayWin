// Classic script: shares the global scope with the other /app/js files; load order is set in index.html.

// ---------- task manager ----------
let tasks = [], taskSort = 'cpu', taskTimer = 0;
async function loadTasks() {
  clearTimeout(taskTimer);
  if ($('#tasksView').hidden) return;
  try {
    const r = await api('/api/tasks');
    if (r.status === 403) { $('#taskList').innerHTML = '<div class="state"><strong>Control desactivado</strong>Actívalo en los ajustes del PC.</div>'; return; }
    tasks = await r.json();
    renderTasks();
  } catch (e) { if (e?.message === 'unauthorized') return; }
  taskTimer = setTimeout(loadTasks, 3000);
}
function renderTasks() {
  const q = $('#taskSearch').value.trim().toLowerCase();
  const list = tasks.filter(t => !q || t.desc.toLowerCase().includes(q) || t.name.toLowerCase().includes(q))
    .sort((a, b) => taskSort === 'mem' ? b.mem - a.mem : (b.cpu - a.cpu) || (b.mem - a.mem)).slice(0, 80);
  const box = $('#taskList');
  box.innerHTML = '';
  for (const t of list) {
    const row = el(`<div class="wrow"><div class="av">${esc(t.desc.trim().charAt(0).toUpperCase() || '?')}</div>
      <div class="meta"><div class="name">${esc(t.desc)}</div>
        <div class="sub">${t.cpu.toFixed(1)}% CPU · ${(t.mem / 1048576).toFixed(0)} MB${t.n > 1 ? ' · ' + t.n + ' procesos' : ''}</div></div>
      <button class="icon-btn" type="button" aria-label="Cerrar ${esc(t.desc)}">${svg('<path d="M18 6 6 18M6 6l12 12"/>', 20)}</button></div>`);
    row.querySelector('button').onclick = () => endTask(t);
    box.appendChild(row);
  }
  if (!list.length) box.innerHTML = '<div class="state"><strong>Sin resultados</strong></div>';
}
async function endTask(t) {
  if (!confirm(`¿Cerrar «${t.desc}»${t.n > 1 ? ` (${t.n} procesos)` : ''}? Se perderá lo que no esté guardado.`)) return;
  try {
    const r = await api('/api/tasks/end', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ name: t.name }) });
    const res = await r.json().catch(() => ({}));
    toast(r.ok ? t.desc + ' cerrado' : (res.error || 'No se pudo cerrar'));
  } catch (e) { if (e?.message !== 'unauthorized') toast('No se pudo cerrar'); }
  setTimeout(loadTasks, 500);
}
$('#taskSearch').oninput = renderTasks;
$('#taskSort').querySelectorAll('button').forEach(b => b.onclick = () => {
  taskSort = b.dataset.s;
  $('#taskSort').querySelectorAll('button').forEach(x => x.setAttribute('aria-checked', x === b));
  renderTasks();
});
function openTasks() {
  if (!current?.token) return;
  $('#taskTitle').textContent = 'Tareas · ' + current.name;
  $('#tasksView').hidden = false;
  document.body.style.overflow = 'hidden';
  $('#taskList').innerHTML = '<div class="skeleton"></div><div class="skeleton"></div><div class="skeleton"></div>';
  loadTasks();
}
$('#taskClose').onclick = () => { $('#tasksView').hidden = true; document.body.style.overflow = ''; clearTimeout(taskTimer); };
$('#ctlGrid').appendChild(el('<button class="btn secondary" id="openTasks" type="button"></button>'));
$('#openTasks').innerHTML = svg('<path d="M3 12h4l3-8 4 16 3-8h4"/>', 20) + 'Tareas';
$('#openTasks').onclick = openTasks;
