import { problemText, useApiMutation } from '@moderato-dev/api';
import { useTranslation } from '@moderato-dev/i18n';
import { Button, Dialog } from '@moderato-dev/ui-contracts';
import { useState } from 'react';
import { cancelPerformanceMutation, getPerformanceQuery } from '@ticketing/api/catalog';

export function CancelPerformanceDialog({
  performanceId,
  onFailure,
}: {
  performanceId: string;
  onFailure: (message: string) => void;
}) {
  const { t } = useTranslation('backoffice');
  const [isOpen, setOpen] = useState(false);
  const cancel = useApiMutation(cancelPerformanceMutation(performanceId), {
    invalidates: [getPerformanceQuery(performanceId).queryKey],
  });
  return (
    <>
      <Button
        variant="danger"
        onPress={() => {
          setOpen(true);
        }}
        testId="cancel-performance"
      >
        {t('performance.cancel')}
      </Button>
      <Dialog
        isOpen={isOpen}
        onOpenChange={setOpen}
        title={t('performance.cancel.title')}
        role="alertdialog"
        actions={
          <>
            <Button
              variant="secondary"
              onPress={() => {
                setOpen(false);
              }}
            >
              {t('performance.cancel.keep')}
            </Button>
            <Button
              variant="danger"
              isPending={cancel.isPending}
              onPress={() => {
                cancel
                  .mutateAsync({})
                  .catch((error: unknown) => {
                    onFailure(problemText(error, t('performance.failed')));
                  })
                  .finally(() => {
                    setOpen(false);
                  });
              }}
            >
              {t('performance.cancel.confirm')}
            </Button>
          </>
        }
      >
        {t('performance.cancel.body')}
      </Dialog>
    </>
  );
}
