import { useTranslation } from '@moderato-dev/i18n';
import { canSave } from '@moderato-dev/shell';
import { Button, Stack } from '@moderato-dev/ui-contracts/components';
import { useState } from 'react';
import type { MailTextResponse } from '../../api/generated/mail-templates/index.js';
import { mailTextsApi, type Reach } from '../../lib/reach.js';
import { ResetDialog } from './ResetDialog.js';
import type { useSaveMailText } from './useSaveMailText.js';

interface MailTextActionsProps {
  form: Parameters<typeof canSave>[0];
  reach: Reach;
  text: MailTextResponse;
  save: ReturnType<typeof useSaveMailText>;
}

export function MailTextActions({ form, reach, text, save }: MailTextActionsProps) {
  const { t } = useTranslation('mail-templates');
  const [isAsking, setIsAsking] = useState(false);
  return (
    <Stack direction="row" gap="sm" wrap>
      <Button
        type="submit"
        testId="mail-text-save"
        isDisabled={!canSave(form)}
        isPending={save.change.isPending}
      >
        {t('save')}
      </Button>
      {text.origin === mailTextsApi[reach].origin ? (
        <Button
          variant="secondary"
          testId="mail-text-reset"
          onPress={() => {
            setIsAsking(true);
          }}
        >
          {t('reset')}
        </Button>
      ) : null}
      {isAsking ? (
        <ResetDialog
          reach={reach}
          reset={save.reset}
          onClose={() => {
            save.reset.reset();
            setIsAsking(false);
          }}
        />
      ) : null}
    </Stack>
  );
}
