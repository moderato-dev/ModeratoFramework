import { useTranslation } from '@moderato-dev/i18n';
import { FormProblem } from '@moderato-dev/shell';
import { Button, Dialog, Stack, Text } from '@moderato-dev/ui-contracts/components';

interface ConfirmDialogProps {
  title: string;
  /** What happens, in a sentence. */
  consequence: string;
  confirm: string;
  error: unknown;
  isPending: boolean;
  onConfirm: () => void;
  onClose: () => void;
}

/** Asks first, for an end that takes access from more than one user or that nobody can undo. */
export function ConfirmDialog(props: ConfirmDialogProps) {
  const { title, consequence, confirm, error, isPending, onConfirm, onClose } = props;
  const { t } = useTranslation('authorization-server');
  return (
    <Dialog
      isOpen
      testId="confirm-dialog"
      title={title}
      onOpenChange={(isOpen) => {
        if (!isOpen) {
          onClose();
        }
      }}
      actions={
        <>
          <Button variant="secondary" testId="confirm-cancel" onPress={onClose}>
            {t('cancel')}
          </Button>
          <Button variant="danger" testId="confirm" isPending={isPending} onPress={onConfirm}>
            {confirm}
          </Button>
        </>
      }
    >
      <Stack gap="md">
        <FormProblem error={error} testId="confirm-problem" />
        <Text>{consequence}</Text>
      </Stack>
    </Dialog>
  );
}
