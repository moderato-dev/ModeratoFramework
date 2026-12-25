import { useCallback, useEffect, useState } from 'react';
import { appFetch } from '../api.js';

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
    .padEnd(Math.ceil(base64Url.length / 4) * 4, '=');
  return Uint8Array.from(atob(padded), (c) => c.charCodeAt(0));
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
      .then((subscription) => {
        if (!cancelled && subscription) {
          setState('on');
        }
      })
      .catch(() => undefined);
    return () => {
      cancelled = true;
    };
  }, [worker]);

  const enable = useCallback(async () => {
    setPending(true);
    setError(undefined);
    try {
      if ((await Notification.requestPermission()) !== 'granted') {
        setState('denied');
        return;
      }

      const registration = await register(worker);
      const { publicKey } = await appFetch<{ publicKey: string }>(`${path}/key`);
      const subscription = await registration.pushManager.subscribe({
        userVisibleOnly: true,
        applicationServerKey: keyBytes(publicKey),
      });
      const { endpoint, keys } = subscription.toJSON();
      await appFetch<undefined>(`${path}/devices`, {
        method: 'PUT',
        body: JSON.stringify({ endpoint, p256dh: keys?.p256dh, auth: keys?.auth }),
      });
      setState('on');
    } catch (failure) {
      setError(failure);
    } finally {
      setPending(false);
    }
  }, [path, worker]);

  return { state, enable, error, isPending };
}
