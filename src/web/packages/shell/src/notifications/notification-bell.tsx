import { Badge, Popover } from '@moderato-dev/ui-contracts/components';
import { useShell } from '../context.js';
import { defaultInboxPath } from './inbox-api.js';
import { NotificationInbox } from './notification-inbox.js';
import { useInboxState } from './use-inbox.js';

/**
 * The bell of the app bar: the unread count of the open tenant, asked again at the interval the client app set, and
 * the inbox in a popover. `<NotificationBell />`; `path` when the API is mapped elsewhere than `/api/notifications`.
 */
export function NotificationBell({ path = defaultInboxPath }: { path?: string }) {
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
      <NotificationInbox path={path} />
    </Popover>
  );
}
