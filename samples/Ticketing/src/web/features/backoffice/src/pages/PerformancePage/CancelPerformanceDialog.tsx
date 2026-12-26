import { useApiMutation } from '@moderato-dev/api';
import { FormProblem } from '@moderato-dev/shell';
import { useTranslation } from '@moderato-dev/i18n';
import { Button, Dialog } from '@moderato-dev/ui-contracts/components';
import { useState } from 'react';
import { cancelPerformanceMutation, getPerformanceQuery } from '@ticketing/api/catalog';

export function CancelPerformanceDialog({ performanceId }: { performanceId: string }) {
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
          cancel.reset();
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
              testId="confirm-cancel-performance"
              onPress={() => {
                cancel.mutate(
                  {},
                  {
                    onSuccess: () => {
                      setOpen(false);
                    },
                  },
                );
              }}
            >
              {t('performance.cancel.confirm')}
            </Button>
          </>
        }
      >
        <FormProblem error={cancel.error} />
        {t('performance.cancel.body')}
      </Dialog>
    </>
  );
}
