import { useCallback, useEffect, useState } from 'react';
import { appFetch } from '../api.js';

const base64Group = 4;

export type PushState = 'unsupported' | 'denied' | 'off' | 'on';

export const defaultPushPath = '/api/notifications/push';

/** The service worker the template serves; it shows the push and opens the notification on a tap. */
export const defaultPushWorker = '/sw.js';

const isSupported = () =>
  typeof navigator !== 'undefined' &&
  'serviceWorker' in navigator &&
  typeof window !== 'undefined' &&
  'PushManager' in window &&
  'Notification' in window;

function keyBytes(base64Url: string): Uint8Array<ArrayBuffer> {
  const padded = base64Url
    .replace(/-/g, '+')
    .replace(/_/g, '/')
    .padEnd(Math.ceil(base64Url.length / base64Group) * base64Group, '=');
  return Uint8Array.from(atob(padded), (c) => c.charCodeAt(0));
}

function saveDevice(path: string, subscription: PushSubscription) {
  const { endpoint, keys } = subscription.toJSON();
  return appFetch<undefined>(`${path}/devices`, {
    method: 'PUT',
    body: JSON.stringify({ endpoint, p256dh: keys?.p256dh, auth: keys?.auth }),
  });
}

async function register(worker: string) {
  await navigator.serviceWorker.register(worker);
  return navigator.serviceWorker.ready;
}

/**
 * Web push of this browser: `state`, and `enable` (asks the permission, subscribes with the VAPID key of the server
 * and saves the subscription for the signed-in user). Without support (or on an iOS tab that is not installed) the
 * state is `unsupported`.
 */
export function usePushSubscription(path = defaultPushPath, worker = defaultPushWorker) {
  const [state, setState] = useState<PushState>(isSupported() ? 'off' : 'unsupported');
  const [error, setError] = useState<unknown>();
  const [isPending, setPending] = useState(false);

  useEffect(() => {
    if (!isSupported()) {
      return;
    }

    if (Notification.permission === 'denied') {
      setState('denied');
      return;
    }

    let cancelled = false;
    void navigator.serviceWorker
      .getRegistration(worker)
      .then((registration) => registration?.pushManager.getSubscription())
      .then(async (subscription) => {
        // The server may not know this device (failed save, removed, other user): save it again before 'on'.
        if (subscription) {
          await saveDevice(path, subscription);
          if (!cancelled) {
            setState('on');
          }
        }
      })
      .catch(() => undefined);
    return () => {
      cancelled = true;
    };
  }, [path, worker]);

  const enable = useCallback(async () => {
    setPending(true);
    setError(undefined);
    try {
      const permission = await Notification.requestPermission();
      if (permission !== 'granted') {
        setState(permission === 'denied' ? 'denied' : 'off');
        return;
      }

      const registration = await register(worker);
      const { publicKey } = await appFetch<{ publicKey: string }>(`${path}/key`);
      const subscription = await registration.pushManager.subscribe({
        userVisibleOnly: true,
        applicationServerKey: keyBytes(publicKey),
      });
      await saveDevice(path, subscription);
      setState('on');
    } catch (failure) {
      setError(failure);
    } finally {
      setPending(false);
    }
  }, [path, worker]);

  return { state, enable, error, isPending };
}
