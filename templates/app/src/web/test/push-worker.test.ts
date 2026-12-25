import { readFileSync } from 'node:fs';
import { join } from 'node:path';
import { runInNewContext } from 'node:vm';
import { describe, expect, it } from 'vitest';

type Listener = (event: unknown) => void;

/** Runs public/sw.js as the browser does: a worker scope with listeners. */
function worker(
  windows: {
    url: string;
    focus: () => Promise<unknown>;
    navigate: (url: string) => Promise<unknown>;
  }[] = [],
) {
  const listeners = new Map<string, Listener>();
  const shown: { title: string; options: { body: string; tag: string; data: { url: string } } }[] =
    [];
  const opened: string[] = [];
  const self = {
    location: new URL('https://app.example/'),
    addEventListener: (type: string, listener: Listener) => listeners.set(type, listener),
    skipWaiting: () => undefined,
    clients: {
      claim: () => Promise.resolve(),
      matchAll: () => Promise.resolve(windows),
      openWindow: (url: string) => {
        opened.push(url);
        return Promise.resolve();
      },
    },
    registration: {
      showNotification: (title: string, options: (typeof shown)[number]['options']) => {
        shown.push({ title, options });
        return Promise.resolve();
      },
    },
  };
  runInNewContext(readFileSync(join(process.cwd(), 'public', 'sw.js'), 'utf8'), { self, URL });
  const fire = async (type: string, event: Record<string, unknown>) => {
    let work: Promise<unknown> = Promise.resolve();
    listeners.get(type)?.({ ...event, waitUntil: (p: Promise<unknown>) => (work = p) });
    await work;
  };
  return { fire, shown, opened };
}

const click = (url: string | undefined) => ({
  notification: { close: () => undefined, data: url === undefined ? undefined : { url } },
});

describe('The push service worker', () => {
  it('shows the title and body of the push, tagged with the notification', async () => {
    const { fire, shown } = worker();
    const data = {
      json: () => ({
        id: 'n1',
        title: 'Ticket assigned',
        body: 'Ticket 7',
        url: '/notifications/n1',
      }),
    };

    await fire('push', { data });

    expect(shown).toEqual([
      {
        title: 'Ticket assigned',
        options: { body: 'Ticket 7', tag: 'n1', data: { url: '/notifications/n1' } },
      },
    ]);
  });

  it('still shows a neutral message when the push has no readable payload', async () => {
    const { fire, shown } = worker();

    await fire('push', {
      data: {
        json: () => {
          throw new Error('not json');
        },
      },
    });

    expect(shown).toHaveLength(1);
    expect(shown[0]?.title).toBe('New message');
  });

  it('opens the notification detail screen in a new window on a tap', async () => {
    const { fire, opened } = worker();

    await fire('notificationclick', click('/notifications/n1'));

    expect(opened).toEqual(['https://app.example/notifications/n1']);
  });

  it('reuses an open window of the app on a tap', async () => {
    const navigated: string[] = [];
    const open = {
      url: 'https://app.example/tickets',
      focus: () => Promise.resolve(open),
      navigate: (url: string) => {
        navigated.push(url);
        return Promise.resolve();
      },
    };
    const { fire, opened } = worker([open]);

    await fire('notificationclick', click('/notifications/n1'));

    expect(navigated).toEqual(['https://app.example/notifications/n1']);
    expect(opened).toEqual([]);
  });

  it('never opens an address outside the app', async () => {
    const { fire, opened } = worker();

    await fire('notificationclick', click('https://evil.example/phish'));

    expect(opened).toEqual(['https://app.example/']);
  });
});
