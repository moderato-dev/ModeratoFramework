import { useApiMutation } from '@moderato-dev/api';
import { useTranslation, type Translation } from '@moderato-dev/i18n';
import { FormField, SchemaForm, useSchemaForm } from '@moderato-dev/shell';
import { Button, Dialog, TextField } from '@moderato-dev/ui-contracts/components';
import { useMemo } from 'react';
import { z } from 'zod/mini';
import type * as Model from '@ticketing/api/payments';
import { paymentsQueries, refundPayment } from '@ticketing/api/payments';

const refundReasonMaxLength = 200;

const refundSchema = (t: Translation<'backoffice'>['t']) =>
  z.object({
    reason: z
      .string()
      .check(
        z.trim(),
        z.minLength(1, t('refund.reasonRequired')),
        z.maxLength(refundReasonMaxLength, t('form.tooLong', { max: refundReasonMaxLength })),
      ),
  });

interface Props {
  payment: Model.PaymentListItem;
  onClose: () => void;
}

export function RefundDialog({ payment, onClose }: Props) {
  const { t } = useTranslation('backoffice');
  const refund = useApiMutation(
    (v: { paymentId: string; body: Model.RefundPaymentRequest }, init) =>
      refundPayment(v.paymentId, v.body, init),
    { invalidates: [paymentsQueries.all()] },
  );
  const schema = useMemo(() => refundSchema(t), [t]);
  const form = useSchemaForm({
    schema,
    defaultValues: { reason: '' },
    error: refund.error,
    onSubmit: (body) => {
      refund.mutate({ paymentId: payment.paymentId, body }, { onSuccess: onClose });
    },
  });
  return (
    <Dialog
      isOpen
      onOpenChange={(isOpen) => {
        if (!isOpen) {
          onClose();
        }
      }}
      title={t('refund.title')}
      role="alertdialog"
      actions={
        <>
          <Button variant="secondary" onPress={onClose}>
            {t('refund.keep')}
          </Button>
          <Button
            variant="danger"
            isPending={refund.isPending}
            onPress={() => void form.api.handleSubmit()}
            testId="confirm-refund"
          >
            {t('refund.submit')}
          </Button>
        </>
      }
    >
      <SchemaForm of={form} title={t('refund.title')}>
        <FormField
          of={form}
          as={TextField}
          name="reason"
          label={t('refund.reason')}
          testId="refund-reason"
        />
      </SchemaForm>
    </Dialog>
  );
}
