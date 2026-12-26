import { useApiMutation } from '@moderato-dev/api';
import { useTranslation, type Translation } from '@moderato-dev/i18n';
import {
  bindField,
  fieldConstraints,
  FormProblem,
  schemaValidation,
  useFieldErrors,
} from '@moderato-dev/shell';
import { Button, Dialog, Form, Stack, TextField } from '@moderato-dev/ui-contracts/components';
import { useForm } from '@tanstack/react-form';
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
  const serverErrors = useFieldErrors(refund.error);
  const schema = useMemo(() => refundSchema(t), [t]);
  const form = useForm({
    defaultValues: { reason: '' },
    ...schemaValidation(schema),
    onSubmit: ({ value }) => {
      refund.mutate(
        { paymentId: payment.paymentId, body: schema.parse(value) },
        { onSuccess: onClose },
      );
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
            onPress={() => void form.handleSubmit()}
            testId="confirm-refund"
          >
            {t('refund.submit')}
          </Button>
        </>
      }
    >
      <Form aria-label={t('refund.title')} onSubmit={() => void form.handleSubmit()}>
        <Stack gap="md">
          <FormProblem error={refund.error} />
          <form.Field name="reason">
            {(field) => (
              <TextField
                {...bindField<string>(field, serverErrors)}
                {...fieldConstraints(schema.shape.reason)}
                label={t('refund.reason')}
                testId="refund-reason"
              />
            )}
          </form.Field>
        </Stack>
      </Form>
    </Dialog>
  );
}
