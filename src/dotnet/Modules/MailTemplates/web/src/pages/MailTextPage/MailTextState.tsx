import { useTranslation } from '@moderato-dev/i18n';
import { Alert, Stack, Text } from '@moderato-dev/ui-contracts/components';
import type { MailTextResponse } from '../../api/generated/mail-templates/index.js';
import type { Reach } from '../../lib/reach.js';

/** Which text is in use, and what the admin has to know before changing it. */
export function MailTextState({ reach, text }: { reach: Reach; text: MailTextResponse }) {
  const { t } = useTranslation('mail-templates');
  return (
    <Stack gap="sm">
      <Text tone="muted" testId="mail-text-origin">
        {t(`origin.${text.origin}`)}
      </Text>
      {text.isOutdated ? (
        <Alert tone="warning" title={t('outdated.title')} testId="mail-text-outdated">
          {t('outdated.text')}
        </Alert>
      ) : null}
      {text.canEdit ? null : (
        <Alert tone="info" testId="mail-text-read-only">
          {t(reach === 'platform' ? 'readOnly.platform' : 'readOnly.tenant')}
        </Alert>
      )}
    </Stack>
  );
}
