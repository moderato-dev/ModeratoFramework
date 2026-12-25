import { render, screen, waitFor } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import { notificationDetailPath, notificationsFeature } from '../src/index.js';
import { testApp } from '../src/testing.js';

function open(id: string, { isRead = false, exists = true } = {}) {
  const calls: { method: string; path: string }[] = [];
  const fetch = (request: Request) => {
    const url = new URL(request.url);
    calls.push({ method: request.method, path: url.pathname });
    if (!exists) {
      return Promise.resolve(
        Response.json({ title: 'x', code: 'notifications.not-found' }, { status: 404 }),
      );
    }
    if (request.method === 'POST') {
      return Promise.resolve(new Response(null, { status: 204 }));
    }
    return Promise.resolve(
      Response.json({
        id,
        typeKey: 'tickets.assigned',
        title: 'Ticket assigned',
        body: 'Ticket 7 is yours',
        createdAt: '2026-12-25T10:00:00Z',
        about: null,
        actions: [],
        isRead,
        readAt: null,
        readOnDevice: null,
        archivedAt: null,
      }),
    );
  };
  const app = testApp({
    features: [notificationsFeature()],
    fetch,
    user: { permissions: [] },
    path: notificationDetailPath(id),
  });
  render(app.element);
  return calls;
}

describe('The notification detail screen', () => {
  it('opens on the path of the notification and marks an unread one read', async () => {
    const calls = open('n1');
    expect((await screen.findByTestId('notification-detail-title')).textContent).toBe(
      'Ticket assigned',
    );
    expect(screen.getByTestId('notification-detail-body').textContent).toBe('Ticket 7 is yours');
    await waitFor(() => {
      expect(calls).toContainEqual({ method: 'POST', path: '/api/notifications/n1/read' });
    });
  });

  it('leaves a read notification alone', async () => {
    const calls = open('n2', { isRead: true });
    await screen.findByTestId('notification-detail-title');
    expect(calls.some((c) => c.method === 'POST')).toBe(false);
  });

  it('shows the problem when the notification is not there', async () => {
    open('gone', { exists: false });
    expect(await screen.findByRole('alert')).toBeTruthy();
  });
});
