import { render, screen, waitFor } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import {
  notificationDetailPath,
  notificationsFeature,
  type NotificationTargets,
} from '../src/index.js';
import { testApp } from '../src/testing.js';

function open(
  id: string,
  {
    isRead = false,
    exists = true,
    targets,
    body,
  }: { isRead?: boolean; exists?: boolean; targets?: NotificationTargets; body?: string } = {},
) {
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
        body: body ?? 'Ticket 7 is yours',
        createdAt: '2026-12-25T10:00:00Z',
        about: { entityType: 'ticket', entityId: '7' },
        actions: [
          { key: 'approve', title: 'Approve', canRunDirectly: false },
          { key: 'snooze', title: 'Snooze', canRunDirectly: true },
        ],
        isRead,
        readAt: null,
        readOnDevice: null,
        archivedAt: null,
      }),
    );
  };
  const app = testApp({
    features: [notificationsFeature(targets)],
    fetch,
    user: { permissions: [] },
    path: notificationDetailPath(id),
  });
  render(app.element);
  return calls;
}

describe('The notification detail screen', () => {
  it('shows a body in Markdown as bold, list and link, and a link with another protocol as text', async () => {
    open('n1', {
      body: '**Ticket** 7 is [yours](https://a.example) [bad](javascript:alert(1)) \\*\\*plain\\*\\*\n\n- one\n- two',
    });

    const body = await screen.findByTestId('notification-detail-body');

    await waitFor(() => {
      expect(body.querySelector('strong')?.textContent).toBe('Ticket');
    });
    expect(body.querySelector('a')?.getAttribute('href')).toBe('https://a.example');
    expect(body.querySelectorAll('a')).toHaveLength(1);
    expect(body.querySelectorAll('li')).toHaveLength(2);
    expect(body.textContent).toContain('**plain**');
    expect(body.querySelectorAll('strong')).toHaveLength(1);
  });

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

  it('links the item it is about', async () => {
    open('n3', { targets: { items: { ticket: (id) => `/tickets/${id}` } } });
    const link = await screen.findByTestId('notification-item-n3');
    expect(link.getAttribute('href')).toBe('/tickets/7');
  });

  it('runs an action only after the user confirmed it', async () => {
    const done: string[] = [];
    const approve = (item: { id: string }) => Promise.resolve(done.push(item.id));
    open('n4', { targets: { actions: { 'tickets.assigned': { approve } } } });

    await userEvent.click(await screen.findByTestId('notification-action-approve-n4'));
    expect(screen.getByTestId('notification-asked-n4').textContent).toContain('Approve');
    await userEvent.click(screen.getByTestId('notification-cancel-n4'));
    expect(done).toEqual([]);

    await userEvent.click(screen.getByTestId('notification-action-approve-n4'));
    await userEvent.click(screen.getByTestId('notification-confirm-n4'));
    await waitFor(() => {
      expect(done).toEqual(['n4']);
    });
  });

  it('runs an action that may run directly at once, and shows its error', async () => {
    const snooze = () => Promise.reject(new Error('down'));
    open('n5', { targets: { actions: { 'tickets.assigned': { snooze } } } });

    await userEvent.click(await screen.findByTestId('notification-action-snooze-n5'));

    expect(await screen.findByRole('alert')).toBeTruthy();
  });

  it('shows no link and no action the app does not name', async () => {
    open('n6');
    await screen.findByTestId('notification-detail-title');
    expect(screen.queryByTestId('notification-item-n6')).toBeNull();
    expect(screen.queryByTestId('notification-action-approve-n6')).toBeNull();
  });

  it('shows the problem when the notification is not there', async () => {
    open('gone', { exists: false });
    expect(await screen.findByRole('alert')).toBeTruthy();
  });
});
