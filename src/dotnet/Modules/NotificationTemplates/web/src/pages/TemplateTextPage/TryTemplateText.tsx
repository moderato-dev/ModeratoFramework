import { useTranslation } from '@moderato-dev/i18n';
import { FormProblem } from '@moderato-dev/shell';
import { Button, Card, Stack, Text } from '@moderato-dev/ui-contracts/components';
import { TextPreview } from './TextPreview.js';
import type { useTryTemplateText } from './useTryTemplateText.js';

interface TryTemplateTextProps {
  tries: ReturnType<typeof useTryTemplateText>;
  onPreview: () => void;
}

/** Shows the text with sample values: nothing is saved. */
export function TryTemplateText({ tries, onPreview }: TryTemplateTextProps) {
  const { t } = useTranslation('notification-templates');
  const { preview } = tries;
  return (
    <Card title={t('try.title')} headingLevel={2}>
      <Stack gap="md">
        <Text tone="muted">{t('try.help')}</Text>
        <Stack direction="row" gap="sm" wrap>
          <Button
            variant="secondary"
            testId="template-text-preview"
            isPending={preview.isPending}
            onPress={onPreview}
          >
            {t('preview')}
          </Button>
        </Stack>
        <FormProblem error={preview.error} testId="preview-problem" />
        {preview.data ? <TextPreview preview={preview.data} /> : null}
      </Stack>
    </Card>
  );
}
