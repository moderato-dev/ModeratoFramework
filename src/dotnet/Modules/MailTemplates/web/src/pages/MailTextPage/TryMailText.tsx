import { useTranslation } from '@moderato-dev/i18n';
import { FormProblem } from '@moderato-dev/shell';
import { Alert, Button, Card, Stack, Text } from '@moderato-dev/ui-contracts/components';
import { MailPreview } from './MailPreview.js';
import type { useTryMailText } from './useTryMailText.js';

interface TryMailTextProps {
  tries: ReturnType<typeof useTryMailText>;
  onPreview: () => void;
  onSendTest: () => void;
}

/** Shows the mail with sample data, or sends it to the admin: nothing is saved. */
export function TryMailText({ tries, onPreview, onSendTest }: TryMailTextProps) {
  const { t } = useTranslation('mail-templates');
  const { preview, test } = tries;
  return (
    <Card title={t('try.title')} headingLevel={2}>
      <Stack gap="md">
        <Text tone="muted">{t('try.help')}</Text>
        <Stack direction="row" gap="sm" wrap>
          <Button
            variant="secondary"
            testId="mail-text-preview"
            isPending={preview.isPending}
            onPress={onPreview}
          >
            {t('preview')}
          </Button>
          <Button
            variant="secondary"
            testId="mail-text-test"
            isPending={test.isPending}
            onPress={onSendTest}
          >
            {t('test')}
          </Button>
        </Stack>
        <FormProblem error={preview.error} testId="preview-problem" />
        <FormProblem error={test.error} testId="test-problem" />
        {test.isSuccess ? (
          <Alert tone="success" live="polite" testId="test-sent">
            {t('test.sent')}
          </Alert>
        ) : null}
        {preview.data ? <MailPreview mail={preview.data} /> : null}
      </Stack>
    </Card>
  );
}
