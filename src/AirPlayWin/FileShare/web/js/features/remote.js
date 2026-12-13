// Classic script: shares the global scope with the other /app/js files; load order is set in index.html.

// ---------- remote access through Tailscale ----------
const onTailnet = h => /\.ts\.net$/i.test(h) || /^100\.(6[4-9]|[7-9]\d|1[01]\d|12[0-7])\./.test(h);
async function openRemoteSheet() {
  if (!current?.token) return;
  $('#rmTitle').textContent = 'Usar ' + current.name + ' fuera de casa';
  $('#rmField').hidden = true; $('#rmOpen').hidden = true;
  $('#rmState').textContent = 'Comprobando Tailscale en el PC…';
  $('#remoteSheet').hidden = false;
  try {
    const info = await (await api('/api/remote')).json();
    if (!info.installed) { $('#rmState').textContent = 'Tailscale no está instalado en el PC. Instálalo desde Más ajustes → Acceso desde fuera.'; return; }
    if (!info.running || !info.url) { $('#rmState').textContent = 'Tailscale está instalado en el PC pero no conectado. Ábrelo desde la bandeja del sistema.'; return; }
    const link = info.url + '/?t=' + encodeURIComponent(current.token);
    $('#rmUrl').value = info.url;
    $('#rmField').hidden = false;
    $('#rmOpen').href = link; $('#rmOpen').hidden = false;
    $('#rmState').textContent = onTailnet(location.hostname)
      ? 'Ya estás usando la dirección remota: añádela a la pantalla de inicio si aún no lo hiciste.'
      : info.https ? 'Listo, con HTTPS. Usa este icono como el único: funciona en casa y fuera, y si Tailscale está apagado salta solo a la dirección de casa.'
                   : 'Listo. Con HTTPS activado en el PC, el icono remoto funcionaría siempre (también al abrirlo en frío) y recibirías notificaciones.';
  } catch { $('#rmState').textContent = 'No se pudo consultar el PC.'; }
}
$('#rmAppStore').innerHTML = svg('<path d="M12 3v12M7 10l5 5 5-5"/><path d="M5 21h14"/>', 18) + 'Tailscale en el iPhone (App Store)';
$('#rmClose').onclick = () => { $('#remoteSheet').hidden = true; };
$('#remoteSheet').onclick = e => { if (e.target.id === 'remoteSheet') $('#remoteSheet').hidden = true; };
$('.more').appendChild(el('<button class="btn secondary" id="remoteBtn" type="button"></button>'));
$('#remoteBtn').innerHTML = svg('<circle cx="12" cy="12" r="9"/><path d="M3 12h18M12 3a14 14 0 0 1 0 18M12 3a14 14 0 0 0 0 18"/>', 18) + 'Fuera de casa';
$('#remoteBtn').onclick = openRemoteSheet;
