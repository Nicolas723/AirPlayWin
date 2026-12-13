// Classic script: shares the global scope with the other /app/js files; load order is set in index.html.

// ---------- PC status (polled only while the card is on screen) ----------
let statusVisible = false, statusTimer = 0, statusPc = null;
const gb = b => (b / 1073741824).toFixed(b < 10737418240 ? 1 : 0) + ' GB';
const rate = b => b < 1024 ? '0 KB/s' : b < 1048576 ? Math.round(b / 1024) + ' KB/s' : (b / 1048576).toFixed(1) + ' MB/s';
function uptimeText(s) {
  const d = Math.floor(s / 86400), h = Math.floor(s % 86400 / 3600), m = Math.floor(s % 3600 / 60);
  return 'Encendido ' + (d ? `${d} d ${h} h` : h ? `${h} h ${m} min` : `${m} min`);
}
async function loadStatus() {
  clearTimeout(statusTimer);
  if (!current?.token || document.hidden) return;
  const pc = current;
  try {
    const r = await api('/api/status');
    if (!r.ok) throw new Error(r.status);
    const st = await r.json();
    if (pc !== current) return;
    statusPc = pc;
    $('#statusCard').hidden = false;
    renderStatus(st);
  } catch (e) { if (e?.message !== 'unauthorized' && statusPc !== current) $('#statusCard').hidden = true; }
  if (statusVisible) statusTimer = setTimeout(loadStatus, 3000);
}
function renderStatus(st) {
  const memPct = st.memUsed / st.memTotal * 100;
  const tiles = [
    `<div class="stat"><div class="k">CPU</div><div class="v">${Math.round(st.cpu)}<small>%</small></div><div class="bar${st.cpu > 85 ? ' hot' : ''}"><i style="width:${st.cpu.toFixed(1)}%"></i></div></div>`,
    `<div class="stat"><div class="k">Memoria</div><div class="v">${gb(st.memUsed)} <small>de ${gb(st.memTotal)}</small></div><div class="bar${memPct > 85 ? ' hot' : ''}"><i style="width:${memPct.toFixed(1)}%"></i></div></div>`,
    `<div class="stat"><div class="k">Red</div><div class="net">↓ ${rate(st.netDown)}<br>↑ ${rate(st.netUp)}</div></div>`,
  ];
  if (st.battery != null) {
    const left = st.batteryMinutes ? ` · ${Math.floor(st.batteryMinutes / 60)} h ${st.batteryMinutes % 60} min` : '';
    tiles.push(`<div class="stat"><div class="k">Batería</div><div class="v">${st.battery}<small>%${st.charging ? ' · cargando' : left}</small></div><div class="bar${st.battery < 20 && !st.charging ? ' hot' : ''}"><i style="width:${st.battery}%"></i></div></div>`);
  } else {
    const busiest = st.top[0];
    tiles.push(`<div class="stat"><div class="k">Procesos</div><div class="v" style="font-size:16px;margin-top:6px">${busiest ? esc(busiest.name) : '—'}</div><div class="sub">${busiest ? 'el que más CPU usa' : ''}</div></div>`);
  }
  $('#stats').innerHTML = tiles.join('');
  $('#uptime').textContent = uptimeText(st.uptime);
  $('#disks').innerHTML = st.disks.map(d => {
    const used = (d.total - d.free) / d.total * 100;
    return `<div class="disk"><div class="row-top"><span>${esc(d.name)}${d.label ? ' · ' + esc(d.label) : ''}</span><span>${gb(d.free)} libres de ${gb(d.total)}</span></div>
      <div class="bar${used > 90 ? ' hot' : ''}"><i style="width:${used.toFixed(1)}%"></i></div></div>`;
  }).join('');
  $('#topApps').innerHTML = st.top.map(a => `<div class="top-app"><span>${esc(a.name)}</span><span>${a.cpu.toFixed(1)}% · ${(a.mem / 1048576).toFixed(0)} MB</span></div>`).join('');
}
new IntersectionObserver(entries => {
  statusVisible = entries.some(e => e.isIntersecting);
  if (statusVisible) loadStatus(); else clearTimeout(statusTimer);
}).observe($('#statusCard'));
