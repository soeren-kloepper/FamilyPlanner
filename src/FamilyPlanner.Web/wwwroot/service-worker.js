// Minimaler Service Worker für eine installierbare PWA ohne Offline-Caching.
// Alle Netzwerkanfragen (inkl. Blazor SignalR, Authentifizierung und API-Aufrufe)
// werden unverändert vom Browser über das Netzwerk verarbeitet.

self.addEventListener('install', () => {
    self.skipWaiting();
});

self.addEventListener('activate', (event) => {
    event.waitUntil(self.clients.claim());
});

self.addEventListener('fetch', () => {
    // Keine eigene Cache-Logik erforderlich (Online-Only PWA).
});
