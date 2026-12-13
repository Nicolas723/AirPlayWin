// AirPlayWin service worker (HTTPS origins only, e.g. the Tailscale address):
//  - push notifications;
//  - a copy of the page itself and of its files under /app/ (styles, scripts), so the home-screen icon still
//    opens when the PC can't be reached and the page can jump to the other address (LAN <-> Tailscale).
//    API calls and files are never cached.
const SHELL = 'apw-shell-v2';
self.addEventListener('install', () => self.skipWaiting());
self.addEventListener('activate', e => e.waitUntil((async () => {
  for (const k of await caches.keys()) if (k.startsWith('apw-shell-') && k !== SHELL) await caches.delete(k);
  await self.clients.claim();
})()));

// network first (gives up after 4 s), then the saved copy
async function networkFirst(request, key) {
  const cache = await caches.open(SHELL);
  try {
    const net = await Promise.race([
      fetch(request),
      new Promise((_, reject) => setTimeout(() => reject(new Error('timeout')), 4000)),
    ]);
    if (net.ok) await cache.put(key, net.clone());
    return net;
  } catch {
    return (await cache.match(key)) || Response.error();
  }
}

self.addEventListener('fetch', e => {
  const url = new URL(e.request.url);
  if (url.origin !== self.location.origin || e.request.method !== 'GET') return;
  if (e.request.mode === 'navigate' && url.pathname === '/') {
    e.respondWith(networkFirst(e.request, '/'));
  } else if (url.pathname.startsWith('/app/')) {
    e.respondWith(networkFirst(e.request, url.pathname));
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
