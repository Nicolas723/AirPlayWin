// AirPlayWin service worker (HTTPS origins only, e.g. the Tailscale address):
//  - push notifications;
//  - a copy of the page itself and of the files under /app/ it links to (styles, scripts), so the home-screen
//    icon still opens when the PC can't be reached and the page can jump to the other address (LAN <-> Tailscale).
//    API calls and files are never cached.
// The server puts the app version in the page's links (/app/js/core.js?v=1.4.3) and the copies are kept under
// those exact addresses, so a saved page only ever loads the files of its own version. A new page is saved
// only once every file it links to is saved too (storeShell).
const SHELL = 'apw-shell-v3';
const ASSET_LINK = /(?:src|href)="(\/app\/[^"]+)"/g;

// install: save the page and its files first (an older worker's copy is only deleted on activate, after this)
self.addEventListener('install', e => e.waitUntil((async () => {
  const page = await fetch('/', { cache: 'no-store' });
  if (!page.ok) throw new Error('page ' + page.status);
  await storeShell(await caches.open(SHELL), page);
  await self.skipWaiting();
})()));
self.addEventListener('activate', e => e.waitUntil((async () => {
  for (const k of await caches.keys()) if (k.startsWith('apw-shell-') && k !== SHELL) await caches.delete(k);
  await self.clients.claim();
})()));

// Saves the files a page links to that aren't saved yet, then the page under '/', then drops the files of
// other versions. Throws (leaving the saved page as it was) if a file can't be fetched.
async function storeShell(cache, page) {
  const html = await page.clone().text();
  const assets = [...new Set([...html.matchAll(ASSET_LINK)].map(m => m[1]))];
  for (const a of assets) {
    if (await cache.match(a)) continue;
    const r = await fetch(a, { cache: 'no-store' });
    if (!r.ok) throw new Error(a + ' ' + r.status);
    await cache.put(a, r);
  }
  await cache.put('/', page);
  for (const req of await cache.keys()) {
    const u = new URL(req.url);
    if (u.pathname.startsWith('/app/') && !assets.includes(u.pathname + u.search)) await cache.delete(req);
  }
}

// Network first; after 4 s the saved copy, or, when there is none, keep waiting for the network.
// save(cache, copy) stores a good network answer (the worker is kept alive until it is done).
function networkFirst(e, key, save) {
  const net = fetch(e.request);
  e.waitUntil(net.then(r => {
    if (!r.ok) return;
    const copy = r.clone();   // before the page starts reading the body
    return caches.open(SHELL).then(c => save(c, copy));
  }).catch(() => {}));
  e.respondWith((async () => {
    const saved = () => caches.open(SHELL).then(c => c.match(key));
    try {
      const first = await Promise.race([net, new Promise(r => setTimeout(r, 4000, null))]);
      return first || (await saved()) || await net;
    } catch {
      return (await saved()) || Response.error();
    }
  })());
}

self.addEventListener('fetch', e => {
  const url = new URL(e.request.url);
  if (url.origin !== self.location.origin || e.request.method !== 'GET') return;
  if (e.request.mode === 'navigate' && url.pathname === '/') {
    networkFirst(e, '/', storeShell);
  } else if (url.pathname.startsWith('/app/')) {
    const key = url.pathname + url.search;
    networkFirst(e, key, (cache, r) => cache.put(key, r));
  } else if (url.pathname === '/icon-180.png' || url.pathname === '/icon-512.png') {
    e.respondWith(caches.open(SHELL).then(async c => (await c.match(url.pathname)) ||
      fetch(e.request).then(r => { if (r.ok) c.put(url.pathname, r.clone()); return r; })));
  }
});

self.addEventListener('push', e => {
  let d = {};
  try { d = e.data ? e.data.json() : {}; } catch { d = { body: e.data ? e.data.text() : '' }; }
  e.waitUntil(self.registration.showNotification(d.title || 'AirPlayWin', {
    body: d.body || '',
    tag: d.tag || undefined,
    icon: '/icon-180.png',
    badge: '/icon-180.png',
    data: { url: d.url || '/' },
  }));
});

self.addEventListener('notificationclick', e => {
  e.notification.close();
  e.waitUntil(self.clients.matchAll({ type: 'window', includeUncontrolled: true }).then(list => {
    for (const c of list) if ('focus' in c) return c.focus();
    return self.clients.openWindow(e.notification.data?.url || '/');
  }));
});
