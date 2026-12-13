// Fijados por PC en localStorage (navegador y Node).
function pinsKey(pcId) { return 'apw.pins.' + pcId; }

function loadPins(storage, pcId, knownIds, defaults) {
  let list = null;
  try {
    const parsed = JSON.parse(storage.getItem(pinsKey(pcId)));
    if (Array.isArray(parsed)) list = parsed;
  } catch (e) { /* datos corruptos */ }
  if (!list) return defaults.slice();
  const seen = new Set();
  const out = [];
  for (const id of list) {
    if (typeof id === 'string' && knownIds.has(id) && !seen.has(id)) { seen.add(id); out.push(id); }
  }
  return out.length ? out : defaults.slice();
}

function savePins(storage, pcId, ids) {
  try { storage.setItem(pinsKey(pcId), JSON.stringify(ids)); return true; }
  catch (e) { return false; }
}

function togglePin(ids, id) {
  return ids.includes(id) ? ids.filter(x => x !== id) : ids.concat(id);
}

function movePin(ids, id, delta) {
  const i = ids.indexOf(id);
  const j = i + delta;
  if (i < 0 || j < 0 || j >= ids.length) return ids.slice();
  const out = ids.slice();
  out[i] = ids[j];
  out[j] = id;
  return out;
}

if (typeof module !== 'undefined') module.exports = { loadPins, savePins, togglePin, movePin };
else Object.assign(globalThis, { loadPins, savePins, togglePin, movePin });
