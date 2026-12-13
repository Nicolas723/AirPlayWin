// Classic script: shares the global scope with the other /app/js files; load order is set in index.html.

// ---------- PC audio ----------
const SPEAKER = '<path d="M11 5 6 9H3v6h3l5 4z"/>';
const ICON_VOL = SPEAKER + '<path d="M15.5 8.5a5 5 0 0 1 0 7M18.5 5.5a9 9 0 0 1 0 13"/>';
const ICON_MUTED = SPEAKER + '<path d="m16 9 6 6M22 9l-6 6"/>';
const ICON_FOLLOW = '<path d="M17 2l4 4-4 4"/><path d="M3 11V9a3 3 0 0 1 3-3h15M7 22l-4-4 4-4"/><path d="M21 13v2a3 3 0 0 1-3 3H3"/>';
let audio = null, audioMode = store.get('audioMode', 'app'), audioBusy = false, volTimer = null, volDragging = false;
function outIcon(name) {
  if (/auricular|headphone|headset|cascos|airpods|buds/i.test(name)) return '<path d="M3 14v-2a9 9 0 0 1 18 0v2"/><rect x="2" y="14" width="5" height="7" rx="2"/><rect x="17" y="14" width="5" height="7" rx="2"/>';
  if (/hdmi|displayport|nvidia|monitor|samsung|\btv\b|\blg\b/i.test(name)) return ICONS.pc;
  return ICON_VOL;
}
async function loadAudio() {
  if (!current?.token) return;
  const pc = current;
  try {
    const r = await api('/api/audio');
    if (!r.ok) throw new Error(r.status);
    if (pc !== current) return;
    audio = await r.json();
    $('#audioCard').hidden = false;
    renderAudio();
  } catch (e) { if (e?.message !== 'unauthorized') { $('#audioCard').hidden = true; $('#homeVolCard').hidden = true; } }   // older PC versions have no audio API
}
function renderAudio() {
  if (!audio) return;
  const appCtl = audio.app !== null && audio.app !== undefined;
  const mode = appCtl ? audioMode : 'sys';
  $('#audModeApp').hidden = !appCtl;
  $('#audSeg').classList.toggle('one', !appCtl);
  $('#audModeApp').setAttribute('aria-checked', mode === 'app');
  $('#audModeSys').setAttribute('aria-checked', mode === 'sys');
  const list = mode === 'app' ? [{ id: '', name: 'Igual que Windows' }, ...audio.devices] : audio.devices;
  const sel = mode === 'app' ? audio.app : audio.system;
  const box = $('#audioOuts');
  box.innerHTML = '';
  for (const d of list) {
    const note = mode === 'app' && d.id && d.id === audio.system ? '<span class="sub" style="display:block">Salida de Windows</span>' : '';
    const b = el(`<button class="out" type="button" role="radio" aria-checked="${d.id === sel}">
      <span class="tile">${svg(d.id ? outIcon(d.name) : ICON_FOLLOW, 20)}</span>
      <span class="name">${esc(d.name)}${note}</span>
      <span class="ok">${svg('<path d="M20 6 9 17l-5-5"/>', 14, 3)}</span></button>`);
    b.onclick = () => setOutput(d, mode);
    box.appendChild(b);
  }
  if (!volDragging) $('#volRange').value = audio.volume;
  $('#volPct').textContent = audio.muted ? 'Mudo' : audio.volume + '%';
  $('#muteBtn').innerHTML = svg(audio.muted ? ICON_MUTED : ICON_VOL, 22);
  $('#muteBtn').classList.toggle('on', audio.muted);
  $('#muteBtn').setAttribute('aria-label', audio.muted ? 'Quitar silencio del PC' : 'Silenciar el PC');
  renderApps();
  renderHomeVol();
  $('#audioHint').textContent = mode === 'app'
    ? 'Cambia solo por dónde suena lo que envías por AirPlay. El resto del PC sigue igual. El volumen es el general del PC.'
    : 'Cambia la salida predeterminada de Windows: afecta a todo el PC (música, vídeos, juegos…). El volumen es el general del PC.';
}
// per-app volume: rows are updated in place so a slider being dragged is never rebuilt
let appDrag = null;
const appTimers = {};
function renderApps() {
  const apps = audio?.apps || [];
  const box = $('#appVols');
  $('#appsLabel').hidden = !apps.length;
  const rows = new Map([...box.children].map(r => [r.dataset.id, r]));
  const keep = new Set();
  for (const a of apps) {
    keep.add(a.id);
    let row = rows.get(a.id);
    if (!row) {
      row = el(`<div class="appvol"><button class="icon-btn" type="button"></button><div class="an"></div>
        <input type="range" min="0" max="100" step="1"><span class="pct"></span></div>`);
      row.dataset.id = a.id;
      const input = row.querySelector('input'), btn = row.querySelector('button');
      input.setAttribute('aria-label', 'Volumen de ' + a.name);
      input.oninput = () => {
        appDrag = a.id;
        row.querySelector('.pct').textContent = input.value + '%';
        clearTimeout(appTimers[a.id]);
        appTimers[a.id] = setTimeout(() => postAudio({ app: a.id, appVolume: +input.value, appMuted: false }).catch(() => {}), 120);
      };
      input.onchange = () => {
        clearTimeout(appTimers[a.id]);
        postAudio({ app: a.id, appVolume: +input.value, appMuted: false })
          .catch(() => toast('No se pudo cambiar el volumen de ' + a.name))
          .finally(() => { appDrag = null; });
      };
      btn.onclick = () => {
        const cur = (audio?.apps || []).find(x => x.id === a.id);
        postAudio({ app: a.id, appMuted: !cur?.muted }).catch(() => toast('No se pudo silenciar ' + a.name));
      };
      box.appendChild(row);
    }
    row.querySelector('.an').textContent = a.name;
    row.classList.toggle('muted', a.muted);
    const btn = row.querySelector('button');
    btn.innerHTML = svg(a.muted ? ICON_MUTED : ICON_VOL, 20);
    btn.classList.toggle('on', a.muted);
    btn.setAttribute('aria-label', (a.muted ? 'Quitar silencio a ' : 'Silenciar ') + a.name);
    if (appDrag !== a.id) {
      row.querySelector('input').value = a.volume;
      row.querySelector('.pct').textContent = a.volume + '%';
    }
  }
  for (const [id, r] of rows) if (!keep.has(id)) r.remove();
  // keep the server's order
  for (const a of apps) box.appendChild(rows.get(a.id) || box.querySelector(`[data-id="${CSS.escape(a.id)}"]`));
}

async function postAudio(body) {
  const r = await api('/api/audio', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(body) });
  if (!r.ok) throw new Error(r.status);
  audio = await r.json();
  renderAudio();
}
async function setOutput(d, mode) {
  if (audioBusy) return;
  audioBusy = true;
  document.querySelectorAll('.out').forEach(b => b.disabled = true);
  try {
    await postAudio({ target: mode === 'app' ? 'app' : 'system', device: d.id });
    toast((mode === 'app' ? 'AirPlayWin suena en ' : 'Windows suena en ') + (d.id ? d.name : 'la salida de Windows'));
  } catch (e) { if (e.message !== 'unauthorized') toast('No se pudo cambiar la salida'); renderAudio(); }
  finally { audioBusy = false; document.querySelectorAll('.out').forEach(b => b.disabled = false); }
}
$('#audModeApp').onclick = () => { audioMode = 'app'; store.set('audioMode', 'app'); renderAudio(); };
$('#audModeSys').onclick = () => { audioMode = 'sys'; store.set('audioMode', 'sys'); renderAudio(); };
$('#audioRefresh').onclick = () => loadAudio();
$('#volRange').oninput = e => {
  volDragging = true;
  const v = +e.target.value;
  $('#volPct').textContent = v + '%';
  clearTimeout(volTimer);
  volTimer = setTimeout(() => postAudio({ volume: v, muted: false }).catch(() => {}), 120);
};
$('#volRange').onchange = e => {
  clearTimeout(volTimer);
  postAudio({ volume: +e.target.value, muted: false })
    .catch(() => toast('No se pudo cambiar el volumen'))
    .finally(() => { volDragging = false; });
};
$('#muteBtn').onclick = () => postAudio({ muted: !audio?.muted }).catch(() => toast('No se pudo silenciar'));

// compact volume on Inicio (same PC volume as the full card under Más → Audio del PC)
function renderHomeVol() {
  $('#homeVolCard').hidden = !audio;
  if (!audio) return;
  if (!volDragging) $('#homeVol').value = audio.volume;
  $('#homeVolPct').textContent = audio.muted ? 'Mudo' : audio.volume + '%';
  $('#homeMute').innerHTML = icon(audio.muted ? 'speaker-x' : 'speaker-high', 22);
  $('#homeMute').classList.toggle('on', audio.muted);
  $('#homeMute').setAttribute('aria-label', audio.muted ? 'Quitar silencio del PC' : 'Silenciar el PC');
}
$('#homeVol').oninput = e => {
  volDragging = true;
  const v = +e.target.value;
  $('#homeVolPct').textContent = v + '%';
  clearTimeout(volTimer);
  volTimer = setTimeout(() => postAudio({ volume: v, muted: false }).catch(() => {}), 120);
};
$('#homeVol').onchange = e => {
  clearTimeout(volTimer);
  postAudio({ volume: +e.target.value, muted: false })
    .catch(() => toast('No se pudo cambiar el volumen'))
    .finally(() => { volDragging = false; });
};
$('#homeMute').onclick = () => postAudio({ muted: !audio?.muted }).catch(() => toast('No se pudo silenciar'));

// images: PC clipboard image → preview (long-press to save); photo from the iPhone → PC clipboard
$('#clipImgFromPc').innerHTML = svg(ICONS.image, 18) + 'Imagen del PC';
$('#clipImgToPc').innerHTML = svg('<path d="M12 20V8M6 13l6-6 6 6"/><rect x="3" y="3" width="18" height="4" rx="1"/>', 18) + 'Imagen al PC';
$('#clipImgFromPc').onclick = async () => {
  try {
    const r = await api('/api/clip/image');
    if (r.status === 404) { $('#clipHint').textContent = 'El portapapeles del PC no tiene ninguna imagen.'; return; }
    if (!r.ok) throw 0;
    const url = URL.createObjectURL(await r.blob());
    const img = $('#clipImg');
    if (img.dataset.url) URL.revokeObjectURL(img.dataset.url);
    img.dataset.url = url; img.src = url; img.hidden = false;
    $('#clipHint').textContent = 'Mantén pulsada la imagen para guardarla o copiarla.';
  } catch (e) { if (e?.message !== 'unauthorized') toast('No se pudo leer la imagen'); }
};
$('#clipImgToPc').onclick = () => $('#clipImgPicker').click();
$('#clipImgPicker').onchange = async () => {
  const f = $('#clipImgPicker').files[0]; $('#clipImgPicker').value = '';
  if (!f) return;
  try {
    const r = await api('/api/clip/image', { method: 'POST', body: f, headers: { 'Content-Type': f.type || 'application/octet-stream' }, timeout: 60000 });
    if (r.ok) toast('Imagen copiada en ' + current.name + ': pégala con Ctrl+V');
    else { const e = await r.json().catch(() => ({})); toast(e.error || 'No se pudo copiar'); }
  } catch (e) { if (e?.message !== 'unauthorized') toast('No se pudo enviar la imagen'); }
};
