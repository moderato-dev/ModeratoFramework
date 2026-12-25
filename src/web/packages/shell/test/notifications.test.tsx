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

function setup({ failList = false, failState = false, pollIntervalSeconds = 60, extra = 0 } = {}) {
  const items: Item[] = [
    { id: 'a', isRead: false, isArchived: false, readOnDevice: null },
    { id: 'b', isRead: false, isArchived: false, readOnDevice: null },
  ];
  for (let n = 0; n < extra; n++) {
    items.push({ id: `x${n}`, isRead: true, isArchived: false, readOnDevice: null });
  }
  const calls: { method: string; path: string; body: string }[] = [];
  const toResponse = (item: Item) => ({
    id: item.id,
    typeKey: 'tickets.assigned',
    title: `Title ${item.id}`,
    body: `Body ${item.id}`,
    createdAt: '2026-12-25T10:00:00Z',
    about: { entityType: 'ticket', entityId: item.id },
    actions: [{ key: 'approve', title: 'Approve', canRunDirectly: false }],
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
      if (failState) {
        return Response.json({ title: 'x' }, { status: 500 });
      }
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
      const skip = Number(url.searchParams.get('skip') ?? 0);
      const take = Number(url.searchParams.get('take') ?? 20);
      const all = items.filter((i) => i.isArchived === archived);
      return Response.json({
        items: all.slice(skip, skip + take).map(toResponse),
        hasMore: skip + take < all.length,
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
      <NotificationBell
        targets={{
          items: { ticket: (id) => `/tickets/${id}` },
          actions: { 'tickets.assigned': { approve: () => Promise.resolve() } },
        }}
      />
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

  it('shows when an item came, and links its detail screen, its item and its actions', async () => {
    setup();

    expect((await screen.findByTestId('inbox-open-a')).getAttribute('href')).toBe(
      '/notifications/a',
    );
    expect(screen.getByTestId('inbox-time-a').textContent).toContain('2026');
    expect(screen.getByTestId('notification-item-a').getAttribute('href')).toBe('/tickets/a');
    expect(screen.getByTestId('notification-action-approve-a')).toBeTruthy();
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
    expect(await screen.findByTestId('inbox-item-c')).toBeTruthy();
  });

  it('loads the next page with skip when more is asked for', async () => {
    const { calls } = setup({ extra: 25 });
    expect(await screen.findByTestId('inbox-item-a')).toBeTruthy();
    expect(screen.queryByTestId('inbox-item-x19')).toBeNull();

    await userEvent.click(await screen.findByTestId('inbox-more'));

    expect(await screen.findByTestId('inbox-item-x24')).toBeTruthy();
    expect(screen.getByTestId('inbox-item-a')).toBeTruthy();
    expect(calls.some((c) => c.method === 'GET' && c.path === '/api/notifications')).toBe(true);
    expect(screen.queryByTestId('inbox-more')).toBeNull();
  });

  it('keeps the bell and the list when the state cannot be loaded', async () => {
    setup({ failState: true });

    expect(await screen.findByTestId('inbox-item-a')).toBeTruthy();
    expect(screen.queryByTestId('problem')).toBeNull();
  });

  it('shows the problem when the list cannot be loaded', async () => {
    setup({ failList: true });

    expect(await screen.findByTestId('problem')).toBeTruthy();
    expect(screen.getByTestId('notification-unread-count')).toBeTruthy();
    expect(screen.getByTestId('inbox-toggle-archive')).toBeTruthy();
  });
});
