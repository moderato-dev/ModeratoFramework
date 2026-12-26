import { useApiMutation } from '@moderato-dev/api';
import { useTranslation } from '@moderato-dev/i18n';
import { FormProblem } from '@moderato-dev/shell';
import { Button, Dialog } from '@moderato-dev/ui-contracts/components';
import {
  discardDeadLetter,
  platformQueries,
  replayDeadLetter,
  type DeadLetterListItem,
} from '../../api/generated/platform/index.js';

export type ConfirmAction = 'replay' | 'discard';

/** Replay and discard are critical actions: asked first, and only in the app. */
export function ConfirmActionDialog({
  action,
  onClose,
}: {
  action: { kind: ConfirmAction; item: DeadLetterListItem } | null;
  onClose: () => void;
}) {
  const { t } = useTranslation('platform');
  const run = useApiMutation(
    ({ kind, item }: { kind: ConfirmAction; item: DeadLetterListItem }, init) =>
      (kind === 'replay' ? replayDeadLetter : discardDeadLetter)(
        { kind: item.kind, id: item.id },
        init,
      ),
    { invalidates: [platformQueries.all()], onSuccess: onClose },
  );
  const kind = action?.kind ?? 'replay';
  return (
    <Dialog
      isOpen={action !== null}
      role="alertdialog"
      onOpenChange={(isOpen) => {
        if (!isOpen) {
          onClose();
        }
      }}
      title={t(`${kind}.title`, { type: action?.item.type ?? '' })}
      actions={
        <>
          <Button testId="confirm-cancel" onPress={onClose}>
            {t('cancel')}
          </Button>
          <Button
            testId="confirm-action"
            variant={kind === 'discard' ? 'danger' : 'primary'}
            onPress={() => {
              if (action) {
                run.mutate(action);
              }
            }}
          >
            {t(`${kind}.confirm`)}
          </Button>
        </>
      }
    >
      {t(`${kind}.body`)}
      <FormProblem error={run.error} />
    </Dialog>
  );
}
