import { Spinner, Stack, Text } from '@moderato-dev/ui-contracts/components';
import { useShell } from '../context.js';
import { ProblemAlert } from '../problem-alert.js';
import { defaultInboxPath } from './inbox-api.js';
import { useNotification } from './use-notification.js';

/** The detail screen of one notification (`/notifications/<id>`): where a mail or a push opens the app. */
export function NotificationDetail({ id, path = defaultInboxPath }: { id: string; path?: string }) {
  const { notifications } = useShell().messages;
  const { item, markRead } = useNotification(id, path);
  const failure = item.error ?? markRead.error;
  return (
    <Stack gap="md" testId="notification-detail">
      {failure ? <ProblemAlert error={failure} /> : null}
      {item.isPending ? <Spinner label={notifications.title} /> : null}
      {item.data ? (
        <Stack gap="xs">
          <Text weight="bold" testId="notification-detail-title">
            {item.data.title}
          </Text>
          <Text testId="notification-detail-body">{item.data.body}</Text>
          <Text tone="muted" size="sm">
            {new Date(item.data.createdAt).toLocaleString()}
          </Text>
        </Stack>
      ) : null}
    </Stack>
  );
}
