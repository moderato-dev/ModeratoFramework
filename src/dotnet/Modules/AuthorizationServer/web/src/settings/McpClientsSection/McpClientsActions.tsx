import { useTranslation } from '@moderato-dev/i18n';
import { canSave } from '@moderato-dev/shell';
import { Button, Stack } from '@moderato-dev/ui-contracts/components';
import type { McpClientSettingsResponse } from '../../api/generated/authorization-server/index.js';

interface McpClientsActionsProps {
  form: Parameters<typeof canSave>[0];
  settings: McpClientSettingsResponse;
  /** The level this form saves at. */
  level: 'Tenant' | 'Platform';
  isPending: boolean;
  onReset: () => void;
}

export function McpClientsActions(props: McpClientsActionsProps) {
  const { form, settings, level, isPending, onReset } = props;
  const { t } = useTranslation('authorization-server');
  const origins = [
    settings.policyOrigin,
    settings.verifiedClientsOrigin,
    settings.namedClientsOrigin,
  ];
  if (origins.every(({ lockedBy }) => lockedBy !== null)) {
    return null;
  }
  return (
    <Stack direction="row" gap="sm" wrap>
      <Button
        type="submit"
        isDisabled={!canSave(form)}
        isPending={isPending}
        testId="mcp-clients-save"
      >
        {t('settings.save')}
      </Button>
      {origins.some(({ setIn }) => setIn === level) ? (
        <Button
          variant="secondary"
          isDisabled={isPending}
          onPress={onReset}
          testId="mcp-clients-default"
        >
          {t('settings.useDefault')}
        </Button>
      ) : null}
    </Stack>
  );
}
