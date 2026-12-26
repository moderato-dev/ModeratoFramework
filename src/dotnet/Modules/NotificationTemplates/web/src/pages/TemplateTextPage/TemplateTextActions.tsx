import { useTranslation } from '@moderato-dev/i18n';
import { canSave } from '@moderato-dev/shell';
import { Button, Stack } from '@moderato-dev/ui-contracts/components';
import { useState } from 'react';
import type { TemplateTextResponse } from '../../api/generated/notification-templates/index.js';
import { templateTextsApi, type Reach } from '../../lib/reach.js';
import { ResetDialog } from './ResetDialog.js';
import type { useSaveTemplateText } from './useSaveTemplateText.js';

interface TemplateTextActionsProps {
  form: Parameters<typeof canSave>[0];
  reach: Reach;
  text: TemplateTextResponse;
  save: ReturnType<typeof useSaveTemplateText>;
}

export function TemplateTextActions({ form, reach, text, save }: TemplateTextActionsProps) {
  const { t } = useTranslation('notification-templates');
  const [isAsking, setIsAsking] = useState(false);
  return (
    <Stack direction="row" gap="sm" wrap>
      <Button
        type="submit"
        testId="template-text-save"
        isDisabled={!canSave(form)}
        isPending={save.change.isPending}
      >
        {t('save')}
      </Button>
      {text.origin === templateTextsApi[reach].origin ? (
        <Button
          variant="secondary"
          testId="template-text-reset"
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
