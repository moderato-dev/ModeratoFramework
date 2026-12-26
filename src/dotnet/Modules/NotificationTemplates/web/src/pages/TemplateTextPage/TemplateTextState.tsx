import { useTranslation } from '@moderato-dev/i18n';
import { Alert, Stack, Text } from '@moderato-dev/ui-contracts/components';
import type { TemplateTextResponse } from '../../api/generated/notification-templates/index.js';
import type { Reach } from '../../lib/reach.js';

/** Which text is in use, and what the admin has to know before changing it. */
export function TemplateTextState({ reach, text }: { reach: Reach; text: TemplateTextResponse }) {
  const { t } = useTranslation('notification-templates');
  return (
    <Stack gap="sm">
      <Text tone="muted" testId="template-text-origin">
        {t(`origin.${text.origin}`)}
      </Text>
      {text.isOutdated ? (
        <Alert tone="warning" title={t('outdated.title')} testId="template-text-outdated">
          {t('outdated.text')}
        </Alert>
      ) : null}
      {text.canEdit ? null : (
        <Alert tone="info" testId="template-text-read-only">
          {t(reach === 'platform' ? 'readOnly.platform' : 'readOnly.tenant')}
        </Alert>
      )}
    </Stack>
  );
}
