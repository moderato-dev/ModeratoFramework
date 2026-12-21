import { isApiProblem, useApiMutation } from '@moderato-dev/api';
import { useTranslation } from '@moderato-dev/i18n';
import { applyServerErrors, bindField, errorSummaryOf, rules, useAuth, useRouteParams } from '@moderato-dev/shell';
import {
  Alert,
  Badge,
  Button,
  Card,
  DescriptionList,
  Dialog,
  ErrorSummary,
  Form,
  Link,
  PageHeader,
  Spinner,
  Stack,
  Table,
  Text,
  TextField,
  type TableColumn,
  type Tone,
} from '@moderato-dev/ui-contracts';
import { useForm } from '@tanstack/react-form';
import { useQuery, useSuspenseQuery } from '@tanstack/react-query';
import { useState } from 'react';
import { getOrder, getPayment } from '../../api/index.js';
import { applyDiscountCode, cancelOrder, removeDiscountCode, requestCheckout } from '../../api/generated/index.js';
import type * as Model from '../../api/generated/model/index.js';
import { formatMoney, problemText } from '../../lib/format.js';
import { orderRoute as route } from '../../routes.js';

type Order = Model.OrderResponse;
type OrderState = Order['state'];

const stateTone: Record<OrderState, Tone> = { Pending: 'info', AwaitingPayment: 'warning', Paid: 'success', Cancelled: 'neutral', Expired: 'neutral', Refunded: 'neutral' };

export function OrderPage() {
  const { t, language } = useTranslation('booking');
  const { orderId } = useRouteParams(route);
  // While the payment is being made at the PSP, the order changes under us (webhook): keep looking.
  const { data: order } = useSuspenseQuery({
    ...getOrder(orderId),
    refetchInterval: (query) => (query.state.data?.state === 'AwaitingPayment' ? 2000 : false),
  });
  const money = (cents: number) => formatMoney(language, cents, order.currency);
  const discount = order.discount;
  const columns: TableColumn<Order['lines'][number]>[] = [
    { id: 'seat', header: t('order.column.seat'), isRowHeader: true, cell: (l) => `${l.seat} (${l.row})` },
    { id: 'zone', header: t('order.column.zone'), cell: (l) => l.zone },
    { id: 'ticketType', header: t('order.column.ticketType'), cell: (l) => t(`ticketType.${l.ticketType}`) },
    { id: 'price', header: t('order.column.price'), align: 'end', cell: (l) => money(l.unitPriceInCents) },
  ];
  return (
    <Stack gap="lg">
      <PageHeader title={t('order.title')} actions={<Badge tone={stateTone[order.state]}>{t(`state.${order.state}`)}</Badge>} />
      <StatusMessage order={order} />
      <Table caption={t('order.seats')} columns={columns} rows={order.lines} getRowId={(l) => l.seat} />
      <DescriptionList
        items={[
          { term: t('order.priceLevel'), description: t(`priceLevel.${order.priceLevel}`) },
          { term: t('order.subtotal'), description: money(order.subtotalInCents) },
          ...(discount ? [{ term: t('order.discount', { code: discount.code ?? '' }), description: t('order.discountAmount', { amount: money(discount.amountInCents) }) }] : []),
          { term: t('order.total'), description: <Text weight="bold">{money(order.totalInCents)}</Text> },
        ]}
      />
      {order.state === 'Pending' ? <PendingActions order={order} /> : null}
      {order.state === 'AwaitingPayment' ? <PaymentStep orderId={order.orderId} /> : null}
    </Stack>
  );
}

function StatusMessage({ order }: { order: Order }) {
  const { t } = useTranslation('booking');
  switch (order.state) {
    case 'Paid':
    case 'Refunded':
      return <Alert tone="success" title={t(`status.${order.state}.title`)}>{t(`status.${order.state}.body`)}</Alert>;
    case 'Cancelled':
    case 'Expired':
      return <Alert tone="warning" title={t(`status.${order.state}.title`)}>{t(`status.${order.state}.body`)}</Alert>;
    case 'AwaitingPayment':
      return <Alert tone="info" title={t('status.AwaitingPayment.title')}>{null}</Alert>;
    case 'Pending':
      return (
        <Alert tone="info" title={t('order.holdTitle')}>
          {t('order.holdUntil', { when: new Date(order.expiresAt) })}
        </Alert>
      );
  }
}

function PaymentStep({ orderId }: { orderId: string }) {
  const { t } = useTranslation('booking');
  // The payment is created after checkout through the outbox: until then the API answers 404.
  const { data: payment } = useQuery({ ...getPayment(orderId), refetchInterval: 1500, throwOnError: false, retry: false });
  if (payment?.state === 'Failed') return <Alert tone="danger">{t('payment.failed', { reason: payment.failureReason ?? '' })}</Alert>;
  if (payment?.redirectUrl) {
    return (
      <Link to={payment.redirectUrl} isExternal variant="standalone" testId="pay-link">
        {t('payment.pay')}
      </Link>
    );
  }
  return <Spinner label={t('payment.preparing')} />;
}

function PendingActions({ order }: { order: Order }) {
  return (
    <Stack gap="lg">
      <DiscountSection order={order} />
      <BuyerForm order={order} />
      <CancelOrder orderId={order.orderId} />
    </Stack>
  );
}

const codePattern = /^[A-Za-z0-9-]+$/;

function DiscountSection({ order }: { order: Order }) {
  const { t } = useTranslation('booking');
  const invalidates = [getOrder(order.orderId).queryKey];
  const apply = useApiMutation((v: { orderId: string; body: Parameters<typeof applyDiscountCode>[1] }, init) => applyDiscountCode(v.orderId, v.body, init), { invalidates });
  const remove = useApiMutation((v: { orderId: string }, init) => removeDiscountCode(v.orderId, init), { invalidates });
  const [codeError, setCodeError] = useState<string | undefined>();
  const form = useForm({
    defaultValues: { code: '' },
    onSubmit: async ({ value, formApi }) => {
      setCodeError(undefined);
      try {
        await apply.mutateAsync({ orderId: order.orderId, body: { code: value.code.trim() } });
        formApi.reset();
      } catch (error) {
        const unmatched = applyServerErrors(formApi, error);
        if (unmatched.length > 0 || (isApiProblem(error) && error.kind !== 'validation')) setCodeError(problemText(error, t('code.failed')));
      }
    },
  });
  if (order.discount) {
    return (
      <Stack direction="row" align="center">
        <Text>{t('code.applied', { code: order.discount.code ?? '', percentage: order.discount.percentage })}</Text>
        <Button size="sm" variant="secondary" isPending={remove.isPending} onPress={() => void remove.mutateAsync({ orderId: order.orderId })}>
          {t('code.remove')}
        </Button>
      </Stack>
    );
  }
  return (
    <Form aria-label={t('code.form')} onSubmit={() => void form.handleSubmit()}>
      <Stack direction="row" align="end">
        <form.Field
          name="code"
          validators={{
            onSubmit: ({ value }) => rules.required(t('code.required'))({ value }) ?? rules.pattern(codePattern, t('code.invalid'))({ value }),
          }}
        >
          {(field) => {
            const bound = bindField<string>(field);
            return (
              <TextField
                {...bound}
                label={t('code.label')}
                description={t('code.description')}
                maxLength={32}
                pattern="[A-Za-z0-9\-]+"
                autoComplete="off"
                testId="discount-code"
                error={codeError ?? bound.error}
                onChange={(value) => {
                  setCodeError(undefined);
                  bound.onChange(value);
                }}
              />
            );
          }}
        </form.Field>
        <Button type="submit" variant="secondary" isPending={apply.isPending} testId="apply-code">
          {t('code.apply')}
        </Button>
      </Stack>
    </Form>
  );
}

const emailPattern = /^[^@\s]+@[^@\s]+\.[^@\s]+$/;

function BuyerForm({ order }: { order: Order }) {
  const { t } = useTranslation('booking');
  const { user } = useAuth();
  const checkout = useApiMutation((v: { orderId: string; body: Parameters<typeof requestCheckout>[1] }, init) => requestCheckout(v.orderId, v.body, init), { invalidates: [getOrder(order.orderId).queryKey] });
  const [failure, setFailure] = useState<string | undefined>();
  const form = useForm({
    defaultValues: { buyerName: user.name, buyerEmail: user.email ?? '' },
    onSubmit: async ({ value, formApi }) => {
      setFailure(undefined);
      try {
        await checkout.mutateAsync({ orderId: order.orderId, body: { buyerName: value.buyerName.trim(), buyerEmail: value.buyerEmail.trim() } });
      } catch (error) {
        const unmatched = applyServerErrors(formApi, error);
        if (unmatched.length > 0 || (isApiProblem(error) && error.kind !== 'validation')) setFailure(problemText(error, t('buyer.failed')));
      }
    },
  });
  return (
    <Card title={t('buyer.title')} headingLevel={2}>
      <Form
        aria-label={t('buyer.title')}
        onSubmit={() => void form.handleSubmit()}
        summary={
          <form.Subscribe selector={(state) => state.submissionAttempts}>
            {() => <ErrorSummary title={t('buyer.problems')} errors={errorSummaryOf(form)} />}
          </form.Subscribe>
        }
      >
        <Stack gap="md">
          {failure ? <Alert tone="danger" live="assertive">{failure}</Alert> : null}
          <form.Field name="buyerName" validators={{ onSubmit: rules.required(t('buyer.nameRequired')), onBlur: rules.required(t('buyer.nameRequired')) }}>
            {(field) => <TextField {...bindField<string>(field)} label={t('buyer.name')} isRequired maxLength={128} autoComplete="name" testId="buyer-name" />}
          </form.Field>
          <form.Field
            name="buyerEmail"
            validators={{
              onSubmit: ({ value }) => rules.required(t('buyer.emailRequired'))({ value }) ?? rules.pattern(emailPattern, t('buyer.emailInvalid'))({ value }),
            }}
          >
            {(field) => <TextField {...bindField<string>(field)} label={t('buyer.email')} type="email" isRequired maxLength={256} autoComplete="email" testId="buyer-email" />}
          </form.Field>
          <Stack direction="row">
            <Button type="submit" isPending={checkout.isPending} testId="checkout">
              {t('buyer.submit')}
            </Button>
          </Stack>
        </Stack>
      </Form>
    </Card>
  );
}

function CancelOrder({ orderId }: { orderId: string }) {
  const { t } = useTranslation('booking');
  const [isOpen, setOpen] = useState(false);
  const cancel = useApiMutation((v: { orderId: string }, init) => cancelOrder(v.orderId, init), { invalidates: [getOrder(orderId).queryKey] });
  return (
    <Stack direction="row">
      <Button variant="ghost" onPress={() => { setOpen(true); }} testId="cancel-order">
        {t('order.cancel')}
      </Button>
      <Dialog
        isOpen={isOpen}
        onOpenChange={setOpen}
        title={t('order.cancel.title')}
        role="alertdialog"
        actions={
          <>
            <Button variant="secondary" onPress={() => { setOpen(false); }}>
              {t('order.cancel.keep')}
            </Button>
            <Button
              variant="danger"
              isPending={cancel.isPending}
              onPress={() => void cancel.mutateAsync({ orderId }).then(() => { setOpen(false); })}
            >
              {t('order.cancel.confirm')}
            </Button>
          </>
        }
      >
        {t('order.cancel.body')}
      </Dialog>
    </Stack>
  );
}
