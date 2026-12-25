import { Button, EmptyState, Spinner, Stack } from '@moderato-dev/ui-contracts/components';
import { useState } from 'react';
import { useShell } from '../context.js';
import { ProblemAlert } from '../problem-alert.js';
import { InboxEntry } from './inbox-entry.js';
import { defaultInboxPath } from './inbox-api.js';
import type { NotificationTargets } from './notification-targets.js';
import { useInbox } from './use-inbox.js';

/** The list of the open tenant's notifications: inbox or archive, mark all read, archive, more. */
export function NotificationInbox({
  path = defaultInboxPath,
  targets = {},
}: {
  path?: string;
  targets?: NotificationTargets;
}) {
  const { notifications } = useShell().messages;
  const [isArchived, setIsArchived] = useState(false);
  const inbox = useInbox(isArchived, path);
  const { items } = inbox;
  const failure =
    inbox.list.error ?? inbox.markRead.error ?? inbox.markAllRead.error ?? inbox.archive.error;
  return (
    <Stack gap="md" testId="notification-inbox">
      <Stack direction="row" gap="sm" justify="between">
        <Button
          size="sm"
          variant="secondary"
          testId="inbox-toggle-archive"
          onPress={() => {
            setIsArchived(!isArchived);
          }}
        >
          {isArchived ? notifications.showInbox : notifications.showArchive}
        </Button>
        {isArchived ? null : (
          <Button
            size="sm"
            testId="inbox-read-all"
            isPending={inbox.markAllRead.isPending}
            onPress={() => {
              inbox.markAllRead.mutate();
            }}
          >
            {notifications.markAllRead}
          </Button>
        )}
      </Stack>
      {failure ? <ProblemAlert error={failure} /> : null}
      {inbox.list.isPending ? <Spinner label={notifications.title} /> : null}
      {items?.length === 0 ? (
        <EmptyState
          testId="inbox-empty"
          title={isArchived ? notifications.emptyArchive : notifications.empty}
        />
      ) : null}
      {items?.map((item) => (
        <InboxEntry
          key={item.id}
          item={item}
          targets={targets}
          path={path}
          onRead={(id) => {
            inbox.markRead.mutate(id);
          }}
          onArchive={(id) => {
            inbox.archive.mutate(id);
          }}
        />
      ))}
      {inbox.hasMore ? (
        <Button size="sm" variant="ghost" testId="inbox-more" onPress={inbox.showMore}>
          {notifications.loadMore}
        </Button>
      ) : null}
    </Stack>
  );
}
