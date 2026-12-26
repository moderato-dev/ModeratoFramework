import { useTranslation } from '@moderato-dev/i18n';
import { Button, Card, Stack, TextField } from '@moderato-dev/ui-contracts/components';
import type { TemplateTextResponse } from '../../api/generated/notification-templates/index.js';

interface OriginalTextProps {
  text: TemplateTextResponse;
  /** Puts a text in the editor; absent when the admin may not change it. */
  onUse: ((title: string, body: string) => void) | undefined;
}

const nothing = () => undefined;

/** The text as the app has it, to compare with and to copy from. */
export function OriginalText({ text, onUse }: OriginalTextProps) {
  const { t } = useTranslation('notification-templates');
  return (
    <Card title={t('original.title')} headingLevel={2}>
      <Stack gap="md">
        <TextField
          name="originalTitle"
          label={t('title.field')}
          value={text.originalTitle}
          onChange={nothing}
          isReadOnly
          testId="original-title"
        />
        <TextField
          name="originalBody"
          label={t('body')}
          value={text.originalBody}
          onChange={nothing}
          rows={6}
          isReadOnly
          testId="original-body"
        />
        {onUse ? (
          <Button
            variant="secondary"
            testId="original-use"
            onPress={() => {
              onUse(text.originalTitle, text.originalBody);
            }}
          >
            {t('original.use')}
          </Button>
        ) : null}
      </Stack>
    </Card>
  );
}
