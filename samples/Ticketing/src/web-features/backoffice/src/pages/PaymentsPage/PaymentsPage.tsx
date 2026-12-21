import { useApiMutation } from '@moderato-dev/api';
import { useFormat, useTranslation, type Translation } from '@moderato-dev/i18n';
import {
  bindField,
  fieldConstraints,
  FormProblem,
  schemaValidation,
  usePermission,
  useListSearch,
} from '@moderato-dev/shell';
import {
  Badge,
  Button,
  Dialog,
  EmptyState,
  Form,
  PageHeader,
  Pagination,
  Stack,
  Table,
  TextField,
  type TableColumn,
  type Tone,
} from '@moderato-dev/ui-contracts';
import { useForm } from '@tanstack/react-form';
import { keepPreviousData, useQuery } from '@tanstack/react-query';
import { useMemo, useState } from 'react';
import { z } from 'zod/mini';
import type * as Model from '@ticketing/api/model';
import { paymentsQueries, refundPayment } from '@ticketing/api/payments';
import { findPayments } from '../../queries.js';
import { paymentsRoute as route } from '../../routes.js';

type Item = Model.PaymentListItem;
const stateTone: Record<Item['state'], Tone> = {
  Pending: 'warning',
  Succeeded: 'success',
  Failed: 'danger',
  Cancelled: 'neutral',
  Refunded: 'info',
};

export function PaymentsPage() {
  const { t } = useTranslation('backoffice');
  const { money } = useFormat();
  const list = useListSearch(route);
  const canRefund = usePermission('payments.refund');
  const [refunding, setRefunding] = useState<Item | undefined>();
  const { data, isPending } = useQuery({
    ...findPayments(list.query),
    placeholderData: keepPreviousData,
  });
  const pages = list.pagination(data);
  const columns: TableColumn<Item>[] = [
    { id: 'order', header: t('payments.column.order'), isRowHeader: true, cell: (p) => p.orderId },
    {
      id: 'amount',
      header: t('payments.column.amount'),
      align: 'end',
      cell: (p) => money(p.amountInCents, p.currency),
    },
    {
      id: 'state',
      header: t('payments.column.state'),
      cell: (p) => <Badge tone={stateTone[p.state]}>{t(`payments.state.${p.state}`)}</Badge>,
    },
    {
      id: 'started',
      header: t('payments.column.started'),
      cell: (p) => t('payments.started', { when: new Date(p.startedAt) }),
    },
    {
      id: 'actions',
      header: '',
      cell: (p) =>
        canRefund && p.state === 'Succeeded' ? (
          <Button
            size="sm"
            variant="secondary"
            onPress={() => {
              setRefunding(p);
            }}
            testId={`refund-${p.paymentId}`}
          >
            {t('refund.open')}
          </Button>
        ) : null,
    },
  ];
  return (
    <Stack gap="lg">
      <PageHeader title={t('payments.title')} description={t('payments.description')} />
      <Table
        {...list.table}
        caption={t('payments.title')}
        columns={columns}
        rows={data?.items ?? []}
        getRowId={(p) => p.paymentId}
        isLoading={isPending}
        emptyState={<EmptyState title={t('payments.empty')} />}
      />
      {pages ? <Pagination {...pages} /> : null}
      {refunding ? (
        <RefundDialog
          payment={refunding}
          onClose={() => {
            setRefunding(undefined);
          }}
        />
      ) : null}
    </Stack>
  );
}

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

function RefundDialog({ payment, onClose }: { payment: Item; onClose: () => void }) {
  const { t } = useTranslation('backoffice');
  const refund = useApiMutation(
    (v: { paymentId: string; body: Model.RefundPaymentRequest }, init) =>
      refundPayment(v.paymentId, v.body, init),
    { invalidates: [paymentsQueries.all()] },
  );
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
                {...bindField<string>(field)}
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
