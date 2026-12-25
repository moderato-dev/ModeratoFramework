import { Button, Stack, Text } from '@moderato-dev/ui-contracts/components';
import { useShell } from '../context.js';
import { ProblemAlert } from '../problem-alert.js';
import { defaultPushPath, defaultPushWorker, usePushSubscription } from './push-subscription.js';

/**
 * Switches push notifications on for this browser: `<PushToggle />`, for a settings or account page. Shows nothing
 * where the browser cannot receive push. `path` and `worker` when the API or the service worker are elsewhere.
 */
export function PushToggle({
  path = defaultPushPath,
  worker = defaultPushWorker,
}: {
  path?: string;
  worker?: string;
}) {
  const { notifications } = useShell().messages;
  const { state, enable, error, isPending } = usePushSubscription(path, worker);
  if (state === 'unsupported') {
    return null;
  }

  return (
    <Stack gap="sm" testId="push-toggle">
      {error ? <ProblemAlert error={error} /> : null}
      {state === 'off' ? (
        <Button testId="push-enable" isPending={isPending} onPress={() => void enable()}>
          {notifications.pushEnable}
        </Button>
      ) : (
        <Text testId="push-state">
          {state === 'on' ? notifications.pushOn : notifications.pushDenied}
        </Text>
      )}
    </Stack>
  );
}
