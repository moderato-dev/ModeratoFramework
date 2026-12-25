import type { ShellKey } from '../locales/index.js';

/** The texts of the bell and the inbox. */
export interface NotificationMessages {
  title: string;
  empty: string;
  emptyArchive: string;
  unread: string;
  markRead: string;
  markAllRead: string;
  archive: string;
  showArchive: string;
  showInbox: string;
  loadMore: string;
  pushEnable: string;
  pushOn: string;
  pushDenied: string;
  openItem: string;
  confirm: string;
  cancel: string;
  /** Asked before an action that cannot run directly. */
  confirmAction: (action: string) => string;
  /** The accessible name of the bell with the unread count. */
  bell: (count: number) => string;
}

const keys = [
  'title',
  'empty',
  'emptyArchive',
  'unread',
  'markRead',
  'markAllRead',
  'archive',
  'showArchive',
  'showInbox',
  'loadMore',
  'pushEnable',
  'pushOn',
  'pushDenied',
  'openItem',
  'confirm',
  'cancel',
] as const;

export function notificationMessages(
  text: (key: ShellKey, values?: Record<string, string>) => string,
): NotificationMessages {
  const texts = Object.fromEntries(keys.map((k) => [k, text(`notifications.${k}`)])) as Record<
    (typeof keys)[number],
    string
  >;
  return {
    ...texts,
    bell: (count) => text('notifications.bell', { count: String(count) }),
    confirmAction: (action) => text('notifications.confirmAction', { action }),
  };
}
