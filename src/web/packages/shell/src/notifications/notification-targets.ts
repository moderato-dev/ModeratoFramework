import type { InboxItem } from './inbox-api.js';

/**
 * What the app adds to its notifications: one object, for `notificationsFeature(targets)` and
 * `<NotificationBell targets={targets} />`.
 */
export interface NotificationTargets {
  /** The page of an item, per entity type of `About`: `{ ticket: (id) => `/tickets/${id}` }`. */
  items?: Readonly<Record<string, (entityId: string) => string>>;
  /**
   * What an action does, per type key and action key: `{ 'tickets.assigned': { approve: (n) => approve(n) } }`.
   * An action without one is not shown. Its error is shown at the notification.
   */
  actions?: Readonly<
    Record<string, Readonly<Record<string, (item: InboxItem) => Promise<unknown>>>>
  >;
}

/** The page of the item the notification is about; `undefined` = none, or the app names no page for it. */
export const itemPathOf = ({ about }: InboxItem, { items }: NotificationTargets) =>
  about ? items?.[about.entityType]?.(about.entityId) : undefined;

/** The actions the app can do, with what they do. */
export const actionsOf = (item: InboxItem, { actions }: NotificationTargets) =>
  item.actions.flatMap((action) => {
    const run = actions?.[item.typeKey]?.[action.key];
    return run ? [{ ...action, run: () => run(item) }] : [];
  });
