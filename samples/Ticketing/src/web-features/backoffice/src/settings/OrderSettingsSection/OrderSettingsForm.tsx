import { useApiMutation } from '@moderato-dev/api';
import { useTranslation } from '@moderato-dev/i18n';
import {
  bindField,
  canSave,
  fieldConstraints,
  FormErrorSummary,
  FormProblem,
  schemaValidation,
  UnsavedChangesGuard,
  useSettingField,
  useFieldErrors,
} from '@moderato-dev/shell';
import { Button, Form, NumberField, Stack } from '@moderato-dev/ui-contracts/components';
import { useForm } from '@tanstack/react-form';
import type * as Model from '@ticketing/api/reservations';
import { changeOrderSettingsMutation, reservationsQueries } from '@ticketing/api/reservations';
import { useMemo } from 'react';
import { orderSettingsSchema } from './orderSettingsSchema.js';

export function OrderSettingsForm({ settings }: { settings: Model.OrderSettingsResponse }) {
  const { t } = useTranslation('backoffice');
  const setting = useSettingField();
  const origin = settings.maxSeatsPerOrderOrigin;
  const highest = settings.highestMaxSeatsPerOrder;
  const save = useApiMutation(changeOrderSettingsMutation(), {
    invalidates: [reservationsQueries.all()],
  });
  const serverErrors = useFieldErrors(save.error);
  const schema = useMemo(() => orderSettingsSchema(t, highest), [t, highest]);
  const form = useForm({
    defaultValues: { maxSeatsPerOrder: settings.maxSeatsPerOrder },
    ...schemaValidation(schema),
    onSubmit: ({ value }) => {
      change(schema.parse(value));
    },
  });

  // The saved settings are loaded again before `onSuccess`: they are the new original values.
  const change = (request: Model.ChangeOrderSettingsRequest) => {
    save.mutate(request, {
      onSuccess: () => {
        form.reset();
      },
    });
  };

  return (
    <Form
      aria-label={t('settings.orders')}
      onSubmit={() => void form.handleSubmit()}
      summary={
        <>
          <FormProblem error={save.error} testId="order-settings-problem" />
          <FormErrorSummary form={form} title={t('settings.orders')} />
        </>
      }
    >
      <Stack gap="md">
        <form.Field name="maxSeatsPerOrder">
          {(field) => (
            <NumberField
              {...bindField<number | null>(field, serverErrors)}
              {...fieldConstraints(schema.shape.maxSeatsPerOrder)}
              {...setting(origin, t('settings.orders.seatsHelp', { max: highest }))}
              label={t('settings.orders.seats')}
              minValue={1}
              maxValue={highest}
              step={1}
              testId="order-settings-seats"
            />
          )}
        </form.Field>
        {origin.lockedBy === null ? (
          <Stack direction="row" gap="sm" wrap>
            <form.Subscribe selector={(state) => state}>
              {() => (
                <Button
                  type="submit"
                  isDisabled={!canSave(form)}
                  isPending={save.isPending}
                  testId="order-settings-save"
                >
                  {t('settings.save')}
                </Button>
              )}
            </form.Subscribe>
            {origin.setIn === 'Tenant' ? (
              <Button
                variant="secondary"
                isDisabled={save.isPending}
                onPress={() => {
                  change({ maxSeatsPerOrder: null });
                }}
                testId="order-settings-default"
              >
                {t('settings.useDefault')}
              </Button>
            ) : null}
          </Stack>
        ) : null}
      </Stack>
      <UnsavedChangesGuard form={form} />
    </Form>
  );
}
