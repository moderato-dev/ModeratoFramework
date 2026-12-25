// The service worker for web push (ADR-0071, #176): shows a push and opens the notification on a tap.
// The payload is the JSON of Moderato.Notifications.Push: { id, typeKey, title, body, url }.
// It has no offline cache; the app shell cache of a PWA is a separate step (ADR-0047).

self.addEventListener('install', () => self.skipWaiting());
self.addEventListener('activate', (event) => event.waitUntil(self.clients.claim()));

self.addEventListener('push', (event) => {
  let message = {};
  try {
    message = event.data ? event.data.json() : {};
  } catch {
    // Not JSON: a neutral message still has to be shown, a push without one is punished by browsers.
  }

  event.waitUntil(
    self.registration.showNotification(message.title || 'New message', {
      body: message.body || '',
      tag: message.id,
      data: { url: message.url },
    }),
  );
});

self.addEventListener('notificationclick', (event) => {
  event.notification.close();
  const url = new URL(event.notification.data?.url || '/', self.location.origin);
  // Only a page of this app: the payload comes over the network.
  const target = url.origin === self.location.origin ? url.href : self.location.origin + '/';
  event.waitUntil(
    self.clients.matchAll({ type: 'window', includeUncontrolled: true }).then((windows) => {
      const open = windows.find((w) => new URL(w.url).origin === self.location.origin);
      return open ? open.focus().then((w) => w.navigate(target)) : self.clients.openWindow(target);
    }),
  );
});
