// Classic script: shares the global scope with the other /app/js files; load order is set in index.html.

// ---------- uploads ----------
const picker = $('#picker'), drop = $('#drop'), queueEl = $('#queue'), filesEl = $('#files');
drop.onclick = () => picker.click();
picker.onchange = () => { enqueue([...picker.files]); picker.value = ''; };
['dragenter', 'dragover'].forEach(ev => drop.addEventListener(ev, e => { e.preventDefault(); drop.classList.add('over'); }));
['dragleave', 'drop'].forEach(ev => drop.addEventListener(ev, e => { e.preventDefault(); drop.classList.remove('over'); }));
drop.addEventListener('drop', e => enqueue([...e.dataTransfer.files]));

let jobs = [], active = null, batchDone = 0, batchTotal = 0;
function enqueue(list) {
  if (!list.length || !current?.token) return;
  if (!active && !jobs.length) { batchDone = 0; batchTotal = 0; }
  for (const f of list) {
    const row = el(`<div class="row">${tile(f.name)}
      <div class="meta"><div class="name">${esc(f.name)}</div>
        <div class="sub">En cola · ${fmtSize(f.size)} → ${esc(current.name)}</div><div class="bar"><i></i></div></div>
      <button class="icon-btn" type="button" aria-label="Cancelar ${esc(f.name)}">${svg('<path d="M18 6 6 18M6 6l12 12"/>', 20)}</button></div>`);
    const job = { f, row, xhr: null, pc: current };
    row.querySelector('button').onclick = () => cancel(job);
    queueEl.prepend(row);
    jobs.push(job);
    batchTotal++;
  }
  updateSummary();
  if (!active) next();
}
function cancel(job) {
  if (job.xhr) job.xhr.abort();
  else { jobs = jobs.filter(j => j !== job); finish(job, 'fail', 'Cancelado'); batchTotal--; updateSummary(); }
}
function finish(job, cls, text) {
  job.row.classList.add(cls);
  job.row.querySelector('.sub').textContent = text;
  const b = job.row.querySelector('button'); b.disabled = true; b.setAttribute('aria-hidden', 'true');
  if (cls === 'done') job.row.querySelector('.bar > i').style.width = '100%';
}
function updateSummary() {
  const s = $('#summary');
  if (!batchTotal) { s.hidden = true; return; }
  s.hidden = false;
  $('#summaryText').textContent = active || jobs.length ? `Enviando ${Math.min(batchDone + 1, batchTotal)} de ${batchTotal}` : `${batchDone} de ${batchTotal} enviados`;
}
function next() {
  active = jobs.shift() || null;
  updateSummary();
  if (!active) {
    if (batchDone) toast(batchDone === 1 ? 'Archivo enviado' : `${batchDone} archivos enviados`);
    return;
  }
  const job = active, { f, row, pc } = job, sub = row.querySelector('.sub'), bar = row.querySelector('.bar > i');
  const xhr = job.xhr = new XMLHttpRequest();
  xhr.open('POST', pc.url + '/api/upload');
  xhr.setRequestHeader('X-File-Name', encodeURIComponent(f.name));
  xhr.setRequestHeader('X-Token', pc.token);
  const started = Date.now();
  xhr.upload.onprogress = e => {
    if (!e.lengthComputable) return;
    const p = e.loaded / e.total, secs = (Date.now() - started) / 1000;
    bar.style.width = (p * 100).toFixed(1) + '%';
    const speed = secs > .5 ? ' · ' + fmtSize(e.loaded / secs) + '/s' : '';
    sub.textContent = `${Math.round(p * 100)}% de ${fmtSize(f.size)}${speed}`;
  };
  xhr.onload = () => {
    if (xhr.status === 200) { batchDone++; finish(job, 'done', `Enviado a ${pc.name} · ${fmtSize(f.size)}`); if (pc === current) refresh(); }
    else finish(job, 'fail', 'Error del servidor (' + xhr.status + ')');
    next();
  };
  xhr.onerror = () => { finish(job, 'fail', 'Error de conexión'); next(); };
  xhr.onabort = () => { finish(job, 'fail', 'Cancelado'); batchTotal--; next(); };
  sub.textContent = `Enviando a ${pc.name}… · ${fmtSize(f.size)}`;
  xhr.send(f);
}

// ---------- files on the selected PC ----------
let lastJson = '';
async function refresh(force) {
  if (!current?.token || document.hidden) return;
  try {
    const r = await api('/api/files');
    if (!r.ok) throw new Error(r.status);
    const text = await r.text();
    setStatus(current);
    if (controlAllowed) loadCaptures();
    if (text === lastJson && !force) return;   // avoid re-rendering (keeps thumbnails stable)
    lastJson = text;
    render(JSON.parse(text));
  } catch (e) {
    if (e.message === 'unauthorized') return;
    setStatus(current, 'Sin conexión con ' + current.name);
    lastJson = '';
    filesEl.innerHTML = `<div class="state">${svg('<path d="M1 1l22 22M16.7 11.1A6 6 0 0 1 18 14M5 12.6a10.9 10.9 0 0 1 5.2-2.6M10.7 5.1A16 16 0 0 1 22.6 9M1.4 9a16 16 0 0 1 4.6-3M8.5 16.1a5 5 0 0 1 7 0M12 20h.01"/>', 34, 1.8)}
      <strong>No se puede conectar con ${esc(current.name)}</strong>Comprueba que AirPlayWin siga abierto y que estés en la misma Wi-Fi.<br>
      <button class="btn" type="button" onclick="refresh(true)">${svg('<path d="M20 11a8 8 0 1 0-2.3 5.7"/><path d="M20 4v7h-7"/>', 18)}Reintentar</button></div>`;
  }
}
function render(files) {
  const count = $('#count');
  count.hidden = !files.length; count.textContent = files.length;
  $('#pcTitle').textContent = 'En ' + current.name;
  if (!files.length) {
    filesEl.innerHTML = `<div class="state">${svg('<path d="M3 7a2 2 0 0 1 2-2h4l2 2h8a2 2 0 0 1 2 2v8a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2z"/>', 38, 1.6)}
      <strong>La carpeta está vacía</strong>Arrastra archivos a la ventana de AirPlayWin en el PC para traerlos aquí.</div>`;
    return;
  }
  const images = files.filter(f => kind(f.name) === 'image' && !/\.hei[cf]$/i.test(f.name));
  const others = files.filter(f => !images.includes(f));
  let html = '';
  if (images.length) {
    html += `<div class="section-label">Fotos</div><div class="grid">` + images.map(f => `<div class="media">
        <a href="${fileUrl(f.name, true)}" target="_blank" rel="noopener" aria-label="Ver ${esc(f.name)}">
          <img loading="lazy" decoding="async" src="${fileUrl(f.name, true)}" alt="${esc(f.name)}"></a>
        <a class="dl" href="${fileUrl(f.name)}" download aria-label="Descargar ${esc(f.name)}"><span>${svg('<path d="M12 4v12M6 11l6 6 6-6M5 20h14"/>', 16, 2.4).replace('currentColor', '#fff')}</span></a></div>`).join('') + `</div>`;
  }
  if (others.length) {
    html += `<div class="section-label ${images.length ? 'list-label' : ''}">Archivos</div><div class="list">` + others.map(f => {
      const date = new Date(f.modified).toLocaleString('es', { day: 'numeric', month: 'short', hour: '2-digit', minute: '2-digit' });
      return `<div class="row">${tile(f.name)}
        <div class="meta"><div class="name">${esc(f.name)}</div><div class="sub">${fmtSize(f.size)} · ${date}</div></div>
        <a class="icon-btn primary" href="${fileUrl(f.name)}" download aria-label="Descargar ${esc(f.name)}">${svg('<path d="M12 4v12M6 11l6 6 6-6M5 20h14"/>', 22)}</a></div>`;
    }).join('') + `</div>`;
  }
  filesEl.innerHTML = html;
}
$('#refreshBtn').onclick = () => refresh(true);

// ---------- PC file explorer ----------
let fsPath = '', fsParent = null;
const PLACE_ICONS = {
  desktop: '<rect x="3" y="4" width="18" height="12" rx="2"/><path d="M8 20h8M12 16v4"/>',
  docs: ICONS.doc, downloads: '<path d="M12 4v12M6 11l6 6 6-6M5 20h14"/>', pictures: ICONS.image, videos: ICONS.video, music: ICONS.audio,
  drive: '<rect x="3" y="7" width="18" height="10" rx="2"/><path d="M7 12h.01M11 12h6"/>',
};
const FOLDER = '<path d="M3 7a2 2 0 0 1 2-2h4l2 2h8a2 2 0 0 1 2 2v8a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2z"/>';
const fsUrl = (path, view) => `${current.url}/api/fs/file?path=${encodeURIComponent(path)}&t=${encodeURIComponent(current.token)}${view ? '&view=1' : ''}`;
const joinPath = (dir, name) => dir.replace(/\\$/, '') + '\\' + name;
async function loadFs(path) {
  const box = $('#fsList');
  box.innerHTML = '<div class="skeleton"></div><div class="skeleton"></div><div class="skeleton"></div>';
  try {
    const r = await api('/api/fs?path=' + encodeURIComponent(path));
    const d = await r.json();
    if (r.status === 403) { box.innerHTML = '<div class="state"><strong>Control desactivado</strong>Actívalo en los ajustes del PC.</div>'; return; }
    if (!r.ok) { toast(d.error || 'No se pudo abrir'); if (fsPath !== path) return; box.innerHTML = `<div class="state"><strong>${esc(d.error || 'No se pudo abrir')}</strong></div>`; return; }
    fsPath = d.path; fsParent = d.parent;
    $('#fsPath').textContent = fsPath || 'Inicio';
    $('#fsUp').style.visibility = fsPath ? 'visible' : 'hidden';
    $('#fsActions').hidden = !fsPath;
    box.innerHTML = '';
    if (!fsPath) {
      for (const p of d.places) {
        const row = el(`<div class="wrow"><div class="av">${svg(PLACE_ICONS[p.kind] || FOLDER, 20)}</div>
          <button class="meta" type="button"><div class="name">${esc(p.name)}</div><div class="sub">${esc(p.path)}</div></button></div>`);
        row.querySelector('.meta').onclick = () => loadFs(p.path);
        box.appendChild(row);
      }
      return;
    }
    if (!d.entries.length) { box.innerHTML = '<div class="state"><strong>Carpeta vacía</strong></div>'; return; }
    for (const e of d.entries) {
      const full = joinPath(fsPath, e.name);
      const date = new Date(e.modified).toLocaleDateString('es', { day: 'numeric', month: 'short', year: 'numeric' });
      const row = el(`<div class="wrow"><div class="av">${svg(e.dir ? FOLDER : ICONS[kind(e.name)], 20)}</div>
        <button class="meta" type="button"><div class="name">${esc(e.name)}</div><div class="sub">${e.dir ? 'Carpeta' : fmtSize(e.size)} · ${date}</div></button>
        ${e.dir ? '' : `<a class="icon-btn" href="${fsUrl(full)}" download aria-label="Descargar ${esc(e.name)}">${svg('<path d="M12 4v12M6 11l6 6 6-6M5 20h14"/>', 20)}</a>`}</div>`);
      row.querySelector('.meta').onclick = () => e.dir ? loadFs(full) : window.open(fsUrl(full, true), '_blank');
      box.appendChild(row);
    }
  } catch (e) { if (e?.message !== 'unauthorized') box.innerHTML = '<div class="state"><strong>No se pudo cargar</strong></div>'; }
}
$('#fsUp').innerHTML = svg('<path d="m15 18-6-6 6-6"/>', 20);
$('#fsUp').onclick = () => loadFs(fsParent || '');
$('#fsHome').onclick = () => loadFs('');
$('#fsUpload').onclick = () => $('#fsPicker').click();
$('#fsPicker').onchange = async () => {
  const files = [...$('#fsPicker').files]; $('#fsPicker').value = '';
  const dir = fsPath, pc = current;
  for (let i = 0; i < files.length; i++) {
    const f = files[i];
    await new Promise(res => {
      const xhr = new XMLHttpRequest();
      xhr.open('POST', `${pc.url}/api/fs/upload?path=${encodeURIComponent(dir)}`);
      xhr.setRequestHeader('X-File-Name', encodeURIComponent(f.name));
      xhr.setRequestHeader('X-Token', pc.token);
      xhr.upload.onprogress = e => { if (e.lengthComputable) $('#fsProgress').textContent = `Subiendo ${i + 1} de ${files.length}: ${f.name} · ${Math.round(e.loaded / e.total * 100)}%`; };
      xhr.onload = () => { if (xhr.status !== 200) toast('No se pudo subir ' + f.name); res(); };
      xhr.onerror = () => { toast('Error de conexión'); res(); };
      xhr.send(f);
    });
  }
  $('#fsProgress').textContent = files.length ? `${files.length} archivo${files.length > 1 ? 's' : ''} subido${files.length > 1 ? 's' : ''}` : '';
  if (fsPath === dir) loadFs(dir);
};
function openFiles() {
  if (!current?.token) return;
  $('#fsTitle').textContent = 'Archivos · ' + current.name;
  $('#filesView').hidden = false;
  document.body.style.overflow = 'hidden';
  $('#fsProgress').textContent = '';
  loadFs('');
}
$('#fsClose').onclick = () => { $('#filesView').hidden = true; document.body.style.overflow = ''; };
$('#openFiles').innerHTML = `<span class="ibox">${icon('folder-simple', 20)}</span><span class="txt"><span class="tt">Explorar el PC</span><span class="st">Navegar por las carpetas</span></span><span class="chev">${icon('caret-right', 20)}</span>`;
$('#openFiles').onclick = openFiles;

// ---------- latest captures and clips (needs control) ----------
let capJson = '';
let capLastCheck = 0;
let capUnavailable = false;
// force: skip the 30 s throttle (entering Archivos, right after a screenshot or clip from the phone)
async function loadCaptures(force) {
  if (!current?.token || (!force && Date.now() - capLastCheck < 30000)) return;
  capLastCheck = Date.now();
  const pc = current;
  try {
    const r = await api('/api/captures');
    if (pc !== current) return;
    if (r.status === 403 || r.status === 404) { capUnavailable = true; $('#captures').hidden = true; $('#capList').innerHTML = ''; capJson = ''; return; }
    if (!r.ok) throw new Error(r.status);
    capUnavailable = false;
    $('#captures').hidden = shellControl !== true;
    const text = await r.text();
    if (text === capJson) return;
    capJson = text;
    renderCaptures(JSON.parse(text));
  } catch (e) {
    if (e?.message === 'unauthorized') return;
    capJson = '';
    capLastCheck = 0;   // retry on the next poll instead of showing the error for 30 s
    $('#capList').innerHTML = '<p class="hint">No se pudieron cargar las capturas.</p>';
  }
}
function renderCaptures(list) {
  if (!list.length) { $('#capList').innerHTML = '<p class="hint">Aún no hay capturas ni clips en el PC.</p>'; return; }
  $('#capList').innerHTML = list.map(c => {
    const date = new Date(c.modified).toLocaleString('es', { day: 'numeric', month: 'short', hour: '2-digit', minute: '2-digit' });
    return `<div class="row" data-cap>
      <span class="ibox">${icon(c.video ? 'film-strip' : 'camera', 20)}</span>
      <div class="meta"><div class="name">${esc(c.name)}</div><div class="sub">${c.video ? 'Clip' : 'Captura'} · ${fmtSize(c.size)} · ${date}</div></div>
      <a class="icon-btn cap-view" href="${fsUrl(c.path, true)}" target="_blank" rel="noopener" aria-label="Ver ${esc(c.name)}">${icon('eye', 22)}</a>
      <a class="icon-btn primary" href="${fsUrl(c.path)}" download aria-label="Descargar ${esc(c.name)}">${icon('download-simple', 22)}</a></div>`;
  }).join('');
}

// ---------- iOS Shortcut setup / help ----------
$('#shortcutBtn').innerHTML = svg('<path d="M13 2 4 14h7l-1 8 9-12h-7z"/>', 18) + 'Configurar Atajo';
$('#helpBtn').innerHTML = svg('<circle cx="12" cy="12" r="9"/><path d="M9.5 9a2.5 2.5 0 1 1 3.5 2.3c-.6.3-1 .9-1 1.6V14M12 17h.01"/>', 18) + 'Ayuda';
function openShortcut() {
  if (!current?.token) return;
  // prefer the stable *.local name for this PC so the Shortcut survives IP changes
  const base = current.self && originInfo?.host ? `http://${originInfo.host}:${originInfo.port}` : current.url;
  $('#scTitle').textContent = 'Atajo «Enviar a ' + current.name + '»';
  $('#scUrl').value = base + '/api/upload';
  $('#scToken').value = current.token;
  $('#shortcutSheet').hidden = false;
}
$('#shortcutBtn').onclick = openShortcut;
$('#scClose').onclick = () => { $('#shortcutSheet').hidden = true; };
document.querySelectorAll('[data-copy]').forEach(b => b.onclick = async () => {
  const input = $('#' + b.dataset.copy);
  let ok = false;
  try { await navigator.clipboard.writeText(input.value); ok = true; } catch {}
  if (!ok) {   // plain-http pages have no async clipboard on iOS: copy from a selection instead
    // force plain text only: otherwise iOS also puts rich text on the clipboard and Shortcuts
    // fails with "could not convert from Rich Text to URL"
    const plain = e => { e.clipboardData.setData('text/plain', input.value); e.preventDefault(); };
    document.addEventListener('copy', plain, { once: true });
    input.focus(); input.setSelectionRange(0, input.value.length);
    try { ok = document.execCommand('copy'); } catch {}
    document.removeEventListener('copy', plain);
  }
  toast(ok ? 'Copiado' : 'Mantén pulsado el campo y elige «Copiar»');
});
