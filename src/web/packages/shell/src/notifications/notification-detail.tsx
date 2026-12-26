import { Spinner, Stack, Text } from '@moderato-dev/ui-contracts/components';
import { useShell } from '../context.js';
import { ProblemAlert } from '../problem-alert.js';
import { defaultInboxPath } from './inbox-api.js';
import { NotificationBody } from './notification-body.js';
import { NotificationActions } from './notification-actions.js';
import type { NotificationTargets } from './notification-targets.js';
import { useNotification } from './use-notification.js';

/** The detail screen of one notification (`/notifications/<id>`): where a mail or a push opens the app. */
export function NotificationDetail({
  id,
  path = defaultInboxPath,
  targets = {},
}: {
  id: string;
  path?: string;
  targets?: NotificationTargets;
}) {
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
          <NotificationBody text={item.data.body} testId="notification-detail-body" />
          <Text tone="muted" size="sm">
            {new Date(item.data.createdAt).toLocaleString()}
          </Text>
          <NotificationActions item={item.data} targets={targets} path={path} />
        </Stack>
      ) : null}
    </Stack>
  );
}
