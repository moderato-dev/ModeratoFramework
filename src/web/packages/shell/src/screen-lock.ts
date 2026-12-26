import { useCallback, useEffect, useSyncExternalStore } from 'react';
import type { User } from './auth.js';

const msPerSecond = 1000;

const activityEvents = ['pointerdown', 'keydown', 'wheel', 'touchstart'] as const;
const activityKey = 'moderato.lastActivity';
const lockedKey = 'moderato.lockedAt';
// Not every key press writes; the other tabs know it some seconds later.
const shareEveryMs = 5000;
// The longest a browser timer can wait.
const longestTimerMs = 2_147_483_647;

// Storage can be unavailable (private mode, quota): the lock then works per tab and does not survive a reload.
const unstored = new Map<string, number>();
const changed = new EventTarget();

function read(key: string): number | undefined {
  try {
    const value = Number(localStorage.getItem(key) ?? Number.NaN);
    return Number.isFinite(value) ? value : unstored.get(key);
  } catch {
    return unstored.get(key);
  }
}

function write(key: string, value: number) {
  try {
    localStorage.setItem(key, String(value));
    unstored.delete(key);
  } catch {
    unstored.set(key, value);
  }
}

const lockAfterMs = (user: User) => (user.lockAfterSeconds ?? 0) * msPerSecond;

// Milliseconds until the screen locks; a sign-in counts as activity.
function remainingMs(user: User, now: number): number {
  const lastActivity = Math.max(read(activityKey) ?? now, user.signedInAt ?? 0);
  return lockAfterMs(user) - Math.max(0, now - lastActivity);
}

// Only a sign-in after the lock opens it, so nothing is stored when it opens: each tenant's session opens itself.
const isLocked = (user: User): boolean =>
  lockAfterMs(user) > 0 &&
  ((read(lockedKey) ?? -1) >= (user.signedInAt ?? 0) || remainingMs(user, Date.now()) <= 0);

function subscribe(listener: () => void) {
  changed.addEventListener('change', listener);
  window.addEventListener('storage', listener);
  return () => {
    changed.removeEventListener('change', listener);
    window.removeEventListener('storage', listener);
  };
}

// Whether the screen is locked: after `lockAfterSeconds` without activity in any tab, until the user signs in again.
export function useScreenLock(user: User): boolean {
  const locked = useSyncExternalStore(
    subscribe,
    useCallback(() => isLocked(user), [user]),
  );
  useEffect(() => {
    if (lockAfterMs(user) === 0) {
      return;
    }
    if (locked) {
      // Also what a reload finds after the time has passed; a clock that was set back must not lock out for longer.
      const lockedAt = read(lockedKey);
      if (lockedAt === undefined || lockedAt < (user.signedInAt ?? 0) || lockedAt > Date.now()) {
        write(lockedKey, Date.now());
      }
      return;
    }
    return watchActivity(user);
  }, [user, locked]);
  return locked;
}

function watchActivity(user: User): () => void {
  let timer: ReturnType<typeof setTimeout>;
  let lastShared = 0;
  const check = () => {
    clearTimeout(timer);
    const remaining = remainingMs(user, Date.now());
    if (remaining <= 0) {
      write(lockedKey, Date.now());
      changed.dispatchEvent(new Event('change'));
      return;
    }
    timer = setTimeout(check, Math.min(remaining, longestTimerMs));
  };
  const share = () => {
    lastShared = Date.now();
    write(activityKey, lastShared);
  };
  const onActivity = () => {
    // Timers stand still while the device sleeps: the first touch after that does not count.
    if (remainingMs(user, Date.now()) <= 0) {
      check();
    } else if (Date.now() - lastShared >= shareEveryMs) {
      share();
    }
  };
  if (read(activityKey) === undefined) {
    share();
  }
  check();
  for (const name of activityEvents) {
    window.addEventListener(name, onActivity, { passive: true, capture: true });
  }
  document.addEventListener('visibilitychange', check);
  return () => {
    clearTimeout(timer);
    for (const name of activityEvents) {
      window.removeEventListener(name, onActivity, { capture: true });
    }
    document.removeEventListener('visibilitychange', check);
  };
}
