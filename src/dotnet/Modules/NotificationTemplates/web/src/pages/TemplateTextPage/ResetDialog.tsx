import { useTranslation } from '@moderato-dev/i18n';
import { FormProblem } from '@moderato-dev/shell';
import { Button, Dialog, Stack, Text } from '@moderato-dev/ui-contracts/components';
import type { Reach } from '../../lib/reach.js';
import type { useSaveTemplateText } from './useSaveTemplateText.js';

interface ResetDialogProps {
  reach: Reach;
  reset: ReturnType<typeof useSaveTemplateText>['reset'];
  onClose: () => void;
}

/** The changed text stays in the versions, so the admin can take it back. */
export function ResetDialog({ reach, reset, onClose }: ResetDialogProps) {
  const { t } = useTranslation('notification-templates');
  return (
    <Dialog
      isOpen
      testId="reset-dialog"
      title={t('reset.title')}
      onOpenChange={(isOpen) => {
        if (!isOpen) {
          onClose();
        }
      }}
      actions={
        <>
          <Button variant="secondary" testId="reset-cancel" onPress={onClose}>
            {t('cancel')}
          </Button>
          <Button
            testId="reset-confirm"
            isPending={reset.isPending}
            onPress={() => {
              reset.mutate({});
            }}
          >
            {t('reset')}
          </Button>
        </>
      }
    >
      <Stack gap="md">
        <FormProblem error={reset.error} testId="reset-problem" />
        <Text>{t(reach === 'platform' ? 'reset.platform' : 'reset.tenant')}</Text>
      </Stack>
    </Dialog>
  );
}
