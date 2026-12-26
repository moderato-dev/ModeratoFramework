import { Badge, Button, Link, Stack, Text } from '@moderato-dev/ui-contracts/components';
import { useShell } from '../context.js';
import { notificationDetailPath, type InboxItem } from './inbox-api.js';
import { NotificationActions } from './notification-actions.js';
import { NotificationBody } from './notification-body.js';
import type { NotificationTargets } from './notification-targets.js';

/** One notification: what it says and when, a link to its detail screen, its item and actions, mark read and archive. */
export function InboxEntry({
  item,
  targets,
  path,
  onRead,
  onArchive,
}: {
  item: InboxItem;
  targets: NotificationTargets;
  path: string;
  onRead: (id: string) => void;
  onArchive: (id: string) => void;
}) {
  const { notifications } = useShell().messages;
  return (
    <Stack gap="xs" testId={`inbox-item-${item.id}`}>
      <Stack direction="row" gap="sm" align="center">
        {item.isRead ? null : (
          <Badge testId={`inbox-unread-${item.id}`}>{notifications.unread}</Badge>
        )}
        <Text weight={item.isRead ? 'regular' : 'bold'}>
          <Link to={notificationDetailPath(item.id)} testId={`inbox-open-${item.id}`}>
            {item.title}
          </Link>
        </Text>
      </Stack>
      <NotificationBody text={item.body} muted />
      <Text tone="muted" size="sm" testId={`inbox-time-${item.id}`}>
        {new Date(item.createdAt).toLocaleString()}
      </Text>
      <NotificationActions item={item} targets={targets} path={path} />
      <Stack direction="row" gap="sm">
        {item.isRead ? null : (
          <Button
            size="sm"
            variant="ghost"
            testId={`inbox-read-${item.id}`}
            onPress={() => {
              onRead(item.id);
            }}
          >
            {notifications.markRead}
          </Button>
        )}
        {item.archivedAt === null ? (
          <Button
            size="sm"
            variant="ghost"
            testId={`inbox-archive-${item.id}`}
            onPress={() => {
              onArchive(item.id);
            }}
          >
            {notifications.archive}
          </Button>
        ) : null}
      </Stack>
    </Stack>
  );
}
