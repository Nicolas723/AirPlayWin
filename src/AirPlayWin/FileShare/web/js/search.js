// Búsqueda pura de funciones del catálogo (navegador y Node).
function normalize(text) {
  return String(text == null ? '' : text)
    .toLowerCase()
    .normalize('NFD')
    .replace(/[\u0300-\u036f]/g, '')
    .replace(/[^a-z0-9]+/g, ' ')
    .trim();
}

function searchCatalog(entries, query) {
  const words = normalize(query).split(' ').filter(Boolean);
  if (!words.length) return [];
  const scored = [];
  for (const e of entries) {
    const title = normalize(e.title);
    const kw = normalize((e.keywords || []).join(' '));
    const sub = normalize(e.subtitle);
    let total = 0;
    let all = true;
    for (const w of words) {
      const s = (title.includes(w) ? 3 : 0) + (kw.includes(w) ? 2 : 0) + (sub.includes(w) ? 1 : 0);
      if (!s) { all = false; break; }
      total += s;
    }
    if (all) scored.push({ e, total, title });
  }
  scored.sort((a, b) => b.total - a.total || (a.title < b.title ? -1 : a.title > b.title ? 1 : 0));
  return scored.map(x => x.e);
}

if (typeof module !== 'undefined') module.exports = { normalize, searchCatalog };
else Object.assign(globalThis, { normalize, searchCatalog });
