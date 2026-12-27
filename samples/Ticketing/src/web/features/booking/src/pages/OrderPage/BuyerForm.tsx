import { useApiMutation } from '@moderato-dev/api';
import { useTranslation, type Translation } from '@moderato-dev/i18n';
import { FormField, SchemaForm, useAuth, useSchemaForm } from '@moderato-dev/shell';
import { Button, Card, Stack, TextField } from '@moderato-dev/ui-contracts/components';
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
  const form = useSchemaForm({
    schema,
    defaultValues: { buyerName: user.name, buyerEmail: user.email ?? '' },
    error: checkout.error,
    onSubmit: checkout.mutate,
  });

  return (
    <Card title={t('buyer.title')} headingLevel={2}>
      <SchemaForm of={form} title={t('buyer.title')} problemsTitle={t('buyer.problems')}>
        <FormField
          of={form}
          as={TextField}
          name="buyerName"
          label={t('buyer.name')}
          autoComplete="name"
          testId="buyer-name"
        />
        <FormField
          of={form}
          as={TextField}
          name="buyerEmail"
          label={t('buyer.email')}
          type="email"
          autoComplete="email"
          testId="buyer-email"
        />
        <Stack direction="row">
          <Button type="submit" isPending={checkout.isPending} testId="checkout">
            {t('buyer.submit')}
          </Button>
        </Stack>
      </SchemaForm>
    </Card>
  );
}
