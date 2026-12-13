// Classic script: shares the global scope with the other /app/js files; load order is set in index.html.

// ---------- push notifications ----------
const isIos = /iPhone|iPad|iPod/.test(navigator.userAgent) || (navigator.platform === 'MacIntel' && navigator.maxTouchPoints > 1);
// update(): look for a new worker on every start (after AirPlayWin is updated on the PC), not only when the browser does
if (window.isSecureContext && 'serviceWorker' in navigator) navigator.serviceWorker.register('/sw.js').then(r => r.update()).catch(() => {});
function b64ToBytes(b64) {
  const s = atob(b64.replace(/-/g, '+').replace(/_/g, '/') + '==='.slice((b64.length + 3) % 4));
  return Uint8Array.from(s, c => c.charCodeAt(0));
}
async function currentSub() {
  if (!window.isSecureContext || !('serviceWorker' in navigator)) return null;
  const reg = await navigator.serviceWorker.getRegistration('/');
  return reg ? reg.pushManager.getSubscription() : null;
}
async function renderPush() {
  const state = $('#pushState'), main = $('#pushMain'), test = $('#pushTest');
  main.hidden = true; test.hidden = true;
  if (!window.isSecureContext) {
    state.innerHTML = 'Las notificaciones necesitan una conexión <b>HTTPS</b>. En el PC: <b>Más ajustes → Acceso desde fuera → Activar HTTPS</b>. Luego abre la app desde <b>Más → Fuera de casa</b> y añádela a la pantalla de inicio.';
    return;
  }
  if (isIos && !navigator.standalone) {
    state.innerHTML = 'En el iPhone solo funcionan con la app <b>añadida a la pantalla de inicio</b>: Compartir → «Añadir a pantalla de inicio», y ábrela desde su icono.';
    return;
  }
  if (!('PushManager' in window) || !('Notification' in window)) { state.textContent = 'Este navegador no admite notificaciones (en iPhone hace falta iOS 16.4 o posterior).'; return; }
  if (Notification.permission === 'denied') { state.textContent = 'Las notificaciones están bloqueadas para esta app: actívalas en Ajustes del iPhone → Notificaciones.'; return; }
  const sub = await currentSub();
  main.hidden = false;
  if (sub) {
    state.textContent = 'Activadas en este dispositivo.';
    main.textContent = 'Desactivar'; main.classList.add('secondary');
    test.hidden = false;
  } else {
    state.textContent = 'Desactivadas.';
    main.textContent = 'Activar'; main.classList.remove('secondary');
  }
}
$('#pushMain').onclick = async () => {
  const main = $('#pushMain');
  main.disabled = true;
  try {
    const sub = await currentSub();
    if (sub) {
      await api('/api/push/unsubscribe', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ endpoint: sub.endpoint }) }).catch(() => {});
      await sub.unsubscribe();
      toast('Notificaciones desactivadas');
    } else {
      if (await Notification.requestPermission() !== 'granted') { toast('Permiso denegado'); return; }
      const reg = await navigator.serviceWorker.register('/sw.js');
      await navigator.serviceWorker.ready;
      const { key } = await (await api('/api/push')).json();
      const newSub = await reg.pushManager.subscribe({ userVisibleOnly: true, applicationServerKey: b64ToBytes(key) });
      const r = await api('/api/push/subscribe', { method: 'POST', headers: { 'Content-Type': 'application/json' },
                                                  body: JSON.stringify({ ...newSub.toJSON(), device: DEVICE }) });
      if (!r.ok) throw new Error('subscribe');
      toast('Notificaciones activadas');
    }
  } catch (e) { if (e?.message !== 'unauthorized') toast('No se pudieron activar'); }
  finally { main.disabled = false; renderPush(); }
};
$('#pushTest').onclick = async () => {
  try {
    const r = await api('/api/push/test', { method: 'POST', timeout: 20000 });
    if (r.ok) toast('Prueba enviada');
    else { const e = await r.json().catch(() => ({})); toast(e.error || 'No se pudo enviar'); }
  } catch (e) { if (e?.message !== 'unauthorized') toast('No se pudo enviar'); }
};
$('#pushClose').onclick = () => { $('#pushSheet').hidden = true; };
$('#pushSheet').onclick = e => { if (e.target.id === 'pushSheet') $('#pushSheet').hidden = true; };
$('.more').appendChild(el('<button class="btn secondary" id="pushBtn" type="button"></button>'));
$('#pushBtn').innerHTML = svg('<path d="M6 8a6 6 0 0 1 12 0c0 7 3 9 3 9H3s3-2 3-9"/><path d="M10.3 21a1.9 1.9 0 0 0 3.4 0"/>', 18) + 'Notificaciones';
function openPush() { if (!current?.token) return; $('#pushTitle').textContent = 'Notificaciones de ' + current.name; $('#pushSheet').hidden = false; renderPush(); }
$('#pushBtn').onclick = openPush;
