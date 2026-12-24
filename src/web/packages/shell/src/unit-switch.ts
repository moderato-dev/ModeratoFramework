import type { AnyRouter } from '@tanstack/react-router';

const storageKey = 'moderato-unit-switch';

interface UnitSwitch {
  /** The page that was open in the previous unit, now in the chosen one. */
  page: string;
  /** The start page of the chosen unit. */
  start: string;
}

let arrival: UnitSwitch | undefined;

/** Opens the same page in another unit; a page that does not exist there gives way to `start`. */
export function switchUnit(
  target: UnitSwitch,
  open: (url: string) => void = (url) => {
    window.location.assign(url);
  },
): void {
  // A new page load: base path, API client and every cached query belong to one unit.
  sessionStorage.setItem(storageKey, JSON.stringify(target));
  open(target.page);
}

/** Called once at startup: whether this page load is a switch to another unit. It counts until the user goes elsewhere. */
export function arriveInUnit(router: AnyRouter): void {
  const stored = sessionStorage.getItem(storageKey);
  sessionStorage.removeItem(storageKey);
  arrival = stored === null ? undefined : (JSON.parse(stored) as UnitSwitch);
  if (arrival) {
    const stop = router.subscribe('onResolved', () => {
      if (window.location.pathname !== arrival?.page) {
        arrival = undefined;
        stop();
      }
    });
  }
}

/** The page to open instead of "page not found" just after a switch; `undefined`: show that it does not exist. */
export function startPageInstead(pathname = window.location.pathname): string | undefined {
  return arrival?.page === pathname && arrival.start !== pathname ? arrival.start : undefined;
}
