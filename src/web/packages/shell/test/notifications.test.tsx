import { render, screen, waitFor } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import { NotificationBell } from '../src/index.js';
import { testApp } from '../src/testing.js';

interface Item {
  id: string;
  isRead: boolean;
  isArchived: boolean;
  readOnDevice: string | null;
}

function setup({ failList = false, pollIntervalSeconds = 60 } = {}) {
  const items: Item[] = [
    { id: 'a', isRead: false, isArchived: false, readOnDevice: null },
    { id: 'b', isRead: false, isArchived: false, readOnDevice: null },
  ];
  const calls: { method: string; path: string; body: string }[] = [];
  const toResponse = (item: Item) => ({
    id: item.id,
    typeKey: 'tickets.assigned',
    title: `Title ${item.id}`,
    body: `Body ${item.id}`,
    createdAt: '2026-12-25T10:00:00Z',
    about: null,
    actions: [],
    isRead: item.isRead,
    readAt: null,
    readOnDevice: item.readOnDevice,
    archivedAt: item.isArchived ? '2026-12-25T11:00:00Z' : null,
  });
  const fetch = async (request: Request) => {
    const url = new URL(request.url);
    const body = await request.text();
    calls.push({ method: request.method, path: url.pathname, body });
    const path = url.pathname.replace('/api/notifications', '');
    if (request.method === 'GET' && path === '/state') {
      return Response.json({
        unreadCount: items.filter((i) => !i.isRead && !i.isArchived).length,
        pollIntervalSeconds,
      });
    }
    if (request.method === 'GET') {
      if (failList) {
        return Response.json({ title: 'x' }, { status: 500 });
      }
      const archived = url.searchParams.get('archived') === 'true';
      return Response.json({
        items: items.filter((i) => i.isArchived === archived).map(toResponse),
        hasMore: false,
      });
    }
    if (path === '/read-all') {
      const open = items.filter((i) => !i.isRead);
      open.forEach((i) => {
        i.isRead = true;
        i.readOnDevice = (JSON.parse(body) as { device: string }).device;
      });
      return Response.json(open.length);
    }
    const [, id, action] = path.split('/');
    const item = items.find((i) => i.id === id);
    if (!item) {
      return Response.json({ title: 'x', code: 'notifications.not-found' }, { status: 404 });
    }
    if (action === 'read') {
      item.isRead = true;
      item.readOnDevice = (JSON.parse(body) as { device: string }).device;
    } else {
      item.isArchived = true;
    }
    return new Response(null, { status: 204 });
  };
  const app = testApp({ features: [], fetch, user: { permissions: [] }, layout: BellLayout });
  render(app.element);
  return { items, calls };
}

function BellLayout({ children }: { children: React.ReactNode }) {
  return (
    <>
      <NotificationBell />
      {children}
    </>
  );
}

describe('The notification bell', () => {
  it('shows the unread count and the list of the open tenant', async () => {
    setup();

    expect((await screen.findByTestId('notification-unread-count')).textContent).toBe('2');
    expect(await screen.findByTestId('inbox-item-a')).toBeTruthy();
    expect(screen.getByTestId('inbox-item-b')).toBeTruthy();
  });

  it('marks one item read with the device that read it, and the count drops', async () => {
    const { calls } = setup();

    await userEvent.click(await screen.findByTestId('inbox-read-a'));

    await waitFor(() => {
      expect(screen.getByTestId('notification-unread-count').textContent).toBe('1');
    });
    const read = calls.find((c) => c.path.endsWith('/a/read'));
    expect(read?.method).toBe('POST');
    expect((JSON.parse(read?.body ?? '{}') as { device: string }).device).toMatch(/^web-/);
    expect(screen.queryByTestId('inbox-read-a')).toBeNull();
  });

  it('marks all read, and the bell shows no count', async () => {
    setup();

    await userEvent.click(await screen.findByTestId('inbox-read-all'));

    await waitFor(() => {
      expect(screen.queryByTestId('notification-unread-count')).toBeNull();
    });
  });

  it('archives an item out of the inbox and shows it in the archive', async () => {
    setup();

    await userEvent.click(await screen.findByTestId('inbox-archive-a'));
    await waitFor(() => {
      expect(screen.queryByTestId('inbox-item-a')).toBeNull();
    });
    await userEvent.click(screen.getByTestId('inbox-toggle-archive'));

    expect(await screen.findByTestId('inbox-item-a')).toBeTruthy();
    expect(screen.queryByTestId('inbox-item-b')).toBeNull();
  });

  it('asks again at the interval the server names', async () => {
    const { items } = setup({ pollIntervalSeconds: 1 });
    expect((await screen.findByTestId('notification-unread-count')).textContent).toBe('2');

    items.push({ id: 'c', isRead: false, isArchived: false, readOnDevice: null });

    await waitFor(
      () => {
        expect(screen.getByTestId('notification-unread-count').textContent).toBe('3');
      },
      { timeout: 4000 },
    );
  });

  it('shows the problem when the list cannot be loaded', async () => {
    setup({ failList: true });

    expect(await screen.findByTestId('problem')).toBeTruthy();
  });
});
