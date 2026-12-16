// VinaExam Lightweight Service Worker (ADR-060 Teacher Offline Attendance + ADR-064 Student PWA Shell)
// HARD SECURITY RULE: NEVER cache /api/* responses, Authorization requests, JWT tokens, exam papers, answer keys, or grades.
const CACHE_NAME = 'vinaexam-shell-v2';
const SHELL_ASSETS = [
  '/',
  '/offline.html',
  '/site.webmanifest',
  '/icon-logo-2-192.png',
  '/icon-logo-2-512.png',
];

self.addEventListener('install', (event) => {
  event.waitUntil(
    caches.open(CACHE_NAME).then((cache) => cache.addAll(SHELL_ASSETS)).catch(() => undefined)
  );
  self.skipWaiting();
});

self.addEventListener('activate', (event) => {
  event.waitUntil(
    caches
      .keys()
      .then((keys) => Promise.all(keys.filter((k) => k !== CACHE_NAME).map((k) => caches.delete(k))))
      .then(() => self.clients.claim())
  );
});

self.addEventListener('fetch', (event) => {
  const { request } = event;
  if (request.method !== 'GET') return;
  if (request.headers.has('Authorization')) return; // Never cache authenticated requests

  const url = new URL(request.url);
  if (url.origin !== self.location.origin) return;
  if (url.pathname.startsWith('/api/')) return; // Never cache /api/* calls

  if (request.mode === 'navigate') {
    event.respondWith(
      fetch(request).catch(() =>
        caches
          .match('/')
          .then((shell) => shell || caches.match('/offline.html'))
          .then((res) => res || Response.error())
      )
    );
    return;
  }

  if (
    url.pathname.startsWith('/assets/') ||
    url.pathname.endsWith('.png') ||
    url.pathname.endsWith('.webmanifest') ||
    url.pathname === '/offline.html'
  ) {
    event.respondWith(
      caches.match(request).then((cached) => {
        const fetched = fetch(request)
          .then((res) => {
            if (res && res.ok) {
              const copy = res.clone();
              caches.open(CACHE_NAME).then((cache) => cache.put(request, copy)).catch(() => undefined);
            }
            return res;
          })
          .catch(() => cached);
        return cached || fetched;
      })
    );
  }
});
