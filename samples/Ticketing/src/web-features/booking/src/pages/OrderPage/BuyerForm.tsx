import { useApiMutation } from '@moderato-dev/api';
import { useTranslation, type Translation } from '@moderato-dev/i18n';
import {
  bindField,
  errorSummaryOf,
  fieldConstraints,
  FormProblem,
  schemaValidation,
  useAuth,
} from '@moderato-dev/shell';
import {
  Button,
  Card,
  ErrorSummary,
  Form,
  Stack,
  TextField,
} from '@moderato-dev/ui-contracts/components';
import { useForm } from '@tanstack/react-form';
import { useMemo } from 'react';
import { z } from 'zod/mini';
import { getOrderQuery, requestCheckoutMutation } from '@ticketing/api/reservations';

const buyerNameMaxLength = 128;
const buyerEmailMaxLength = 256;
const emailPattern = /^[^@\s]+@[^@\s]+\.[^@\s]+$/;

const buyerSchema = (t: Translation<'booking'>['t']) =>
  z.object({
    buyerName: z
      .string()
      .check(
        z.trim(),
        z.minLength(1, t('buyer.nameRequired')),
        z.maxLength(buyerNameMaxLength, t('form.tooLong', { max: buyerNameMaxLength })),
      ),
    buyerEmail: z
      .string()
      .check(
        z.trim(),
        z.minLength(1, t('buyer.emailRequired')),
        z.maxLength(buyerEmailMaxLength, t('form.tooLong', { max: buyerEmailMaxLength })),
        z.regex(emailPattern, t('buyer.emailInvalid')),
      ),
  });

export function BuyerForm({ orderId }: { orderId: string }) {
  const { t } = useTranslation('booking');
  const { user } = useAuth();
  const checkout = useApiMutation(requestCheckoutMutation(orderId), {
    invalidates: [getOrderQuery(orderId).queryKey],
  });
  const schema = useMemo(() => buyerSchema(t), [t]);
  const form = useForm({
    defaultValues: { buyerName: user.name, buyerEmail: user.email ?? '' },
    ...schemaValidation(schema),
    onSubmit: ({ value }) => {
      checkout.mutate(schema.parse(value));
    },
  });
  const summary = (
    <form.Subscribe selector={(state) => state.submissionAttempts}>
      {() => <ErrorSummary title={t('buyer.problems')} errors={errorSummaryOf(form)} />}
    </form.Subscribe>
  );

  return (
    <Card title={t('buyer.title')} headingLevel={2}>
      <Form
        aria-label={t('buyer.title')}
        onSubmit={() => void form.handleSubmit()}
        summary={summary}
      >
        <Stack gap="md">
          <FormProblem error={checkout.error} />
          <form.Field name="buyerName">
            {(field) => (
              <TextField
                {...bindField<string>(field)}
                {...fieldConstraints(schema.shape.buyerName)}
                label={t('buyer.name')}
                autoComplete="name"
                testId="buyer-name"
              />
            )}
          </form.Field>
          <form.Field name="buyerEmail">
            {(field) => (
              <TextField
                {...bindField<string>(field)}
                {...fieldConstraints(schema.shape.buyerEmail)}
                label={t('buyer.email')}
                type="email"
                autoComplete="email"
                testId="buyer-email"
              />
            )}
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
