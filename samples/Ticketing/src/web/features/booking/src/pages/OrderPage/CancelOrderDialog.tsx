import { useApiMutation } from '@moderato-dev/api';
import { useTranslation } from '@moderato-dev/i18n';
import { FormProblem } from '@moderato-dev/shell';
import { Button, Dialog, Stack } from '@moderato-dev/ui-contracts/components';
import { useState } from 'react';
import { cancelOrderMutation, getOrderQuery } from '@ticketing/api/reservations';

export function CancelOrderDialog({ orderId }: { orderId: string }) {
  const { t } = useTranslation('booking');
  const [isOpen, setOpen] = useState(false);
  const cancel = useApiMutation(cancelOrderMutation(orderId), {
    invalidates: [getOrderQuery(orderId).queryKey],
  });
  const actions = (
    <>
      <Button
        variant="secondary"
        onPress={() => {
          setOpen(false);
        }}
      >
        {t('order.cancel.keep')}
      </Button>
      <Button
        variant="danger"
        isPending={cancel.isPending}
        testId="confirm-cancel-order"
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
        {t('order.cancel.confirm')}
      </Button>
    </>
  );

  return (
    <Stack direction="row">
      <Button
        variant="ghost"
        onPress={() => {
          cancel.reset();
          setOpen(true);
        }}
        testId="cancel-order"
      >
        {t('order.cancel')}
      </Button>
      <Dialog
        isOpen={isOpen}
        onOpenChange={setOpen}
        title={t('order.cancel.title')}
        role="alertdialog"
        actions={actions}
      >
        <FormProblem error={cancel.error} />
        {t('order.cancel.body')}
      </Dialog>
    </Stack>
  );
}
