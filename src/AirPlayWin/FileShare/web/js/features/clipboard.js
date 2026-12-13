// Classic script: shares the global scope with the other /app/js files; load order is set in index.html.

// ---------- shared clipboard ----------
$('#clipFromPc').innerHTML = svg('<path d="M12 4v12M6 11l6 6 6-6M5 20h14"/>', 18) + 'Traer del PC';
$('#clipToPc').innerHTML = svg('<path d="M12 20V8M6 13l6-6 6 6M5 4h14"/>', 18) + 'Enviar al PC';
$('#clipToPc').onclick = async () => {
  const text = $('#clipText').value;
  if (!text.trim()) { $('#clipText').focus(); return; }
  try {
    const r = await api('/api/clip', { method: 'POST', body: text, headers: { 'Content-Type': 'text/plain;charset=utf-8' } });
    if (!r.ok) throw 0;
    toast('Copiado en el portapapeles de ' + current.name);
  } catch { toast('No se pudo enviar'); }
};
$('#clipFromPc').onclick = async () => {
  try {
    const { text } = await (await api('/api/clip')).json();
    if (!text) { $('#clipHint').textContent = 'El portapapeles del PC está vacío (o no contiene texto).'; return; }
    const ta = $('#clipText');
    ta.value = text;
    updateOpenBtn();
    let copied = false;
    try { await navigator.clipboard.writeText(text); copied = true; } catch {}
    if (!copied) { ta.focus(); ta.select(); }
    $('#clipHint').textContent = copied ? 'Copiado en el iPhone.' : 'Texto seleccionado: mantén pulsado y elige «Copiar».';
  } catch { toast('No se pudo leer el portapapeles del PC'); }
};
