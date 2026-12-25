import { useTranslation } from '@moderato-dev/i18n';
import { Button, Card, Stack, TextField } from '@moderato-dev/ui-contracts/components';
import type { MailTextResponse } from '../../api/generated/mail-templates/index.js';

interface OriginalTextProps {
  text: MailTextResponse;
  /** Puts a text in the editor; absent when the admin may not change it. */
  onUse: ((subject: string, body: string) => void) | undefined;
}

const nothing = () => undefined;

/** The text as the app has it, to compare with and to copy from. */
export function OriginalText({ text, onUse }: OriginalTextProps) {
  const { t } = useTranslation('mail-templates');
  return (
    <Card title={t('original.title')} headingLevel={2}>
      <Stack gap="md">
        <TextField
          name="originalSubject"
          label={t('subject')}
          value={text.originalSubject}
          onChange={nothing}
          isReadOnly
          testId="original-subject"
        />
        <TextField
          name="originalBody"
          label={t('body')}
          value={text.originalBody}
          onChange={nothing}
          rows={10}
          isReadOnly
          testId="original-body"
        />
        {onUse ? (
          <Button
            variant="secondary"
            testId="original-use"
            onPress={() => {
              onUse(text.originalSubject, text.originalBody);
            }}
          >
            {t('original.use')}
          </Button>
        ) : null}
      </Stack>
    </Card>
  );
}
