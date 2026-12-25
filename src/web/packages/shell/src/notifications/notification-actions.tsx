import { Button, Link, Stack, Text } from '@moderato-dev/ui-contracts/components';
import { useMutation, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { useShell } from '../context.js';
import { ProblemAlert } from '../problem-alert.js';
import type { InboxItem } from './inbox-api.js';
import { actionsOf, itemPathOf, type NotificationTargets } from './notification-targets.js';

/** The link to the item and the actions of a notification; the user confirms an action that cannot run directly. */
export function NotificationActions({
  item,
  targets,
  path,
}: {
  item: InboxItem;
  targets: NotificationTargets;
  path: string;
}) {
  const { notifications } = useShell().messages;
  const queryClient = useQueryClient();
  const [askedKey, setAskedKey] = useState<string>();
  const actions = actionsOf(item, targets);
  const run = useMutation({
    mutationFn: (action: (typeof actions)[number]) => action.run(),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: ['moderato', 'inbox', path] }),
  });
  const itemPath = itemPathOf(item, targets);
  const asked = actions.find((action) => action.key === askedKey);
  if (itemPath === undefined && actions.length === 0) {
    return null;
  }

  return (
    <Stack gap="xs">
      {run.error ? <ProblemAlert error={run.error} /> : null}
      {asked ? (
        <Stack direction="row" gap="sm" align="center" wrap>
          <Text size="sm" testId={`notification-asked-${item.id}`}>
            {notifications.confirmAction(asked.title)}
          </Text>
          <Button
            size="sm"
            testId={`notification-confirm-${item.id}`}
            onPress={() => {
              setAskedKey(undefined);
              run.mutate(asked);
            }}
          >
            {notifications.confirm}
          </Button>
          <Button
            size="sm"
            variant="ghost"
            testId={`notification-cancel-${item.id}`}
            onPress={() => {
              setAskedKey(undefined);
            }}
          >
            {notifications.cancel}
          </Button>
        </Stack>
      ) : (
        <Stack direction="row" gap="sm" align="center" wrap>
          {itemPath === undefined ? null : (
            <Link to={itemPath} variant="standalone" testId={`notification-item-${item.id}`}>
              {notifications.openItem}
            </Link>
          )}
          {actions.map((action) => (
            <Button
              key={action.key}
              size="sm"
              variant="secondary"
              testId={`notification-action-${action.key}-${item.id}`}
              isPending={run.isPending && run.variables.key === action.key}
              onPress={() => {
                if (action.canRunDirectly) {
                  run.mutate(action);
                } else {
                  setAskedKey(action.key);
                }
              }}
            >
              {action.title}
            </Button>
          ))}
        </Stack>
      )}
    </Stack>
  );
}
