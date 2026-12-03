// Cockpit Touch Controller Service Worker
const CACHE_NAME = 'cockpit-touch-v1';

self.addEventListener('install', (event) => {
    self.skipWaiting();
});

self.addEventListener('activate', (event) => {
    event.waitUntil(clients.claim());
});

self.addEventListener('fetch', (event) => {
    // Network-first policy to ensure live telemetry always flows freely
    event.respondWith(
        fetch(event.request).catch(() => caches.match(event.request))
    );
});
