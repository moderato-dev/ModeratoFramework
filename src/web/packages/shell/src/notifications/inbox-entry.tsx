import { Badge, Button, Stack, Text } from '@moderato-dev/ui-contracts/components';
import { useShell } from '../context.js';
import type { InboxItem } from './inbox-api.js';

/** One notification: what it says, its state, and mark read and archive. */
export function InboxEntry({
  item,
  onRead,
  onArchive,
}: {
  item: InboxItem;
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
        <Text weight={item.isRead ? 'regular' : 'bold'}>{item.title}</Text>
      </Stack>
      <Text tone="muted" size="sm">
        {item.body}
      </Text>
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
