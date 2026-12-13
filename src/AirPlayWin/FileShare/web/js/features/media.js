// Classic script: shares the global scope with the other /app/js files; load order is set in index.html.

// ---------- what the PC is playing ----------
const ICON_PLAY = '<path d="M7 4.5v15l13-7.5z" fill="currentColor"/>';
const ICON_PAUSE = '<rect x="6" y="4.5" width="4" height="15" rx="1" fill="currentColor"/><rect x="14" y="4.5" width="4" height="15" rx="1" fill="currentColor"/>';
const ICON_NOTE = '<path d="M9 18V5l11-2v13"/><circle cx="6" cy="18" r="3"/><circle cx="17" cy="16" r="3"/>';
let media = null, mediaAt = 0, mediaArt = '', mediaBusy = false;
$('#npPrev').innerHTML = svg('<path d="M18 5v14L8 12z" fill="currentColor"/><path d="M6 5v14"/>', 26);
$('#npNext').innerHTML = svg('<path d="M6 5v14l10-7z" fill="currentColor"/><path d="M18 5v14"/>', 26);
const fmtTime = s => { s = Math.max(0, Math.floor(s)); return Math.floor(s / 60) + ':' + String(s % 60).padStart(2, '0'); };
async function loadMedia() {
  if (!current?.token || document.hidden || mediaBusy) return;
  const pc = current;
  try {
    const r = await api('/api/media');
    if (!r.ok) throw new Error(r.status);
    const m = await r.json();
    if (pc !== current) return;
    media = m.none ? null : m; mediaAt = Date.now();
    renderMedia();
  } catch (e) { if (e?.message !== 'unauthorized') { media = null; renderMedia(); } }
}
function renderMedia() {
  const card = $('#mediaCard');
  if (!media) { card.hidden = true; return; }
  card.hidden = false;
  $('#npTitle').textContent = media.title || 'Sin título';
  $('#npArtist').textContent = [media.artist, media.album].filter(Boolean).join(' · ');
  $('#npApp span').textContent = media.app;
  $('#npApp').classList.toggle('on', media.playing);
  const art = $('#npArt');
  if (media.art && media.art !== mediaArt) {
    mediaArt = media.art;
    art.style.backgroundImage = `url("${current.url}/api/media/art?t=${encodeURIComponent(current.token)}&v=${media.art}")`;
  } else if (!media.art) { mediaArt = ''; art.style.backgroundImage = ''; }
  art.classList.toggle('has', !!media.art);
  if (!media.art) art.innerHTML = svg(ICON_NOTE, 28, 1.8); else art.innerHTML = '';
  $('#npPlay').innerHTML = svg(media.playing ? ICON_PAUSE : ICON_PLAY, 28);
  $('#npPlay').setAttribute('aria-label', media.playing ? 'Pausar' : 'Reproducir');
  $('#npPlay').disabled = !media.canPlayPause;
  $('#npPrev').disabled = !media.canPrev;
  $('#npNext').disabled = !media.canNext;
  tickMedia();
}
function tickMedia() {
  const show = !!(media && media.duration);
  $('#npTime').hidden = !show;
  if (!show) return;
  let pos = media.position || 0;
  if (media.playing) pos += (Date.now() - mediaAt) / 1000;
  pos = Math.min(pos, media.duration);
  $('#npPos').textContent = fmtTime(pos);
  $('#npDur').textContent = fmtTime(media.duration);
  $('#npBar').style.width = (pos / media.duration * 100).toFixed(2) + '%';
}
async function mediaCmd(action) {
  if (!media) return;
  mediaBusy = true;
  if (action === 'playpause') {   // optimistic: the PC reports the new state a moment later
    media.position = (media.position || 0) + (media.playing ? (Date.now() - mediaAt) / 1000 : 0);
    mediaAt = Date.now(); media.playing = !media.playing; renderMedia();
  }
  try {
    const r = await api('/api/media', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ action }) });
    if (!r.ok) toast(media.app + ' no aceptó la orden');
  } catch (e) { if (e.message !== 'unauthorized') toast('No se pudo enviar la orden'); }
  finally {
    mediaBusy = false;
    setTimeout(loadMedia, 350);
    setTimeout(loadMedia, 1200);
  }
}
$('#npPlay').onclick = () => mediaCmd('playpause');
$('#npNext').onclick = () => mediaCmd('next');
$('#npPrev').onclick = () => mediaCmd('prev');
setInterval(tickMedia, 1000);
setInterval(loadMedia, 3000);
setInterval(() => { if (!appDrag && !volDragging && !audioBusy) loadAudio(); }, 8000);
