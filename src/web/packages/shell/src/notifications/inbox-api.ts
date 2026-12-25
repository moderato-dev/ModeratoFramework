import { appFetch } from '../api.js';

/** An inbox item as `MapNotificationInbox` sends it. */
export interface InboxItem {
  id: string;
  typeKey: string;
  title: string;
  body: string;
  createdAt: string;
  about: { entityType: string; entityId: string } | null;
  actions: readonly { key: string; title: string; canRunDirectly: boolean }[];
  isRead: boolean;
  readAt: string | null;
  readOnDevice: string | null;
  archivedAt: string | null;
}

export interface InboxPage {
  items: readonly InboxItem[];
  hasMore: boolean;
}

/** What the bell needs: the unread count and how often to ask again (set by the client app). */
export interface InboxState {
  unreadCount: number;
  pollIntervalSeconds: number;
}

export const defaultInboxPath = '/api/notifications';

/** The app path of one notification: where a mail or a push opens the app. */
export const notificationDetailPath = (id: string) => `/notifications/${id}`;

const post = (url: string, device?: string) =>
  appFetch<undefined>(url, {
    method: 'POST',
    ...(device === undefined ? {} : { body: JSON.stringify({ device }) }),
  });

export const inboxApi = (path: string) => ({
  state: () => appFetch<InboxState>(`${path}/state`),
  get: (id: string) => appFetch<InboxItem>(`${path}/${id}`),
  list: (isArchived: boolean, skip: number, take: number) =>
    appFetch<InboxPage>(`${path}?archived=${isArchived}&skip=${skip}&take=${take}`),
  markRead: (id: string, device: string) => post(`${path}/${id}/read`, device),
  markAllRead: (device: string) =>
    appFetch<number>(`${path}/read-all`, {
      method: 'POST',
      body: JSON.stringify({ device }),
    }),
  archive: (id: string) => post(`${path}/${id}/archive`),
});
