import { isBusinessProblem, problemText, useApiMutation } from '@moderato-dev/api';
import { useFormat, useTranslation, type Translation } from '@moderato-dev/i18n';
import {
  applyServerErrors,
  bindField,
  fieldConstraints,
  schemaValidation,
  usePermission,
  useRouteSearch,
} from '@moderato-dev/shell';
import {
  Alert,
  Badge,
  Button,
  Dialog,
  EmptyState,
  Form,
  PageHeader,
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
import { Pager } from '../../components/Pager.js';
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
  const { page } = useRouteSearch(route);
  const canRefund = usePermission('payments.refund');
  const [refunding, setRefunding] = useState<Item | undefined>();
  const { data, isPending } = useQuery({
    ...findPayments(page),
    placeholderData: keepPreviousData,
  });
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
        caption={t('payments.title')}
        columns={columns}
        rows={data?.items ?? []}
        getRowId={(p) => p.paymentId}
        isLoading={isPending}
        emptyState={<EmptyState title={t('payments.empty')} />}
      />
      <Pager data={data} to={route.fullPath} />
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
  const [failure, setFailure] = useState<string | undefined>();
  const schema = useMemo(() => refundSchema(t), [t]);
  const form = useForm({
    defaultValues: { reason: '' },
    ...schemaValidation(schema),
    onSubmit: async ({ value, formApi }) => {
      setFailure(undefined);
      try {
        await refund.mutateAsync({ paymentId: payment.paymentId, body: schema.parse(value) });
        onClose();
      } catch (error) {
        const unmatched = applyServerErrors(formApi, error);
        if (unmatched.length > 0 || isBusinessProblem(error)) {
          setFailure(problemText(error, t('refund.failed')));
        }
      }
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
          {failure ? (
            <Alert tone="danger" live="assertive">
              {failure}
            </Alert>
          ) : null}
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
