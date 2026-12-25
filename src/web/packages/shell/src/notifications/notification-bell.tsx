import { Badge, Popover } from '@moderato-dev/ui-contracts/components';
import { useShell } from '../context.js';
import { defaultInboxPath } from './inbox-api.js';
import { NotificationInbox } from './notification-inbox.js';
import type { NotificationTargets } from './notification-targets.js';
import { useInboxState } from './use-inbox.js';

/**
 * The bell of the app bar: the unread count of the open tenant, asked again at the interval the client app set, and
 * the inbox in a popover. `targets`: the pages of the items and what the actions do; `path` when the API is mapped
 * elsewhere than `/api/notifications`.
 */
export function NotificationBell({
  path = defaultInboxPath,
  targets = {},
}: {
  path?: string;
  targets?: NotificationTargets;
}) {
  const { notifications } = useShell().messages;
  const { data } = useInboxState(path);
  const count = data?.unreadCount ?? 0;
  return (
    <Popover
      testId="notification-bell"
      triggerLabel={notifications.bell(count)}
      trigger={
        <>
          <span aria-hidden="true">🔔</span>
          {count > 0 ? <Badge testId="notification-unread-count">{String(count)}</Badge> : null}
        </>
      }
    >
      <NotificationInbox path={path} targets={targets} />
    </Popover>
  );
}
