import { useTranslation } from '@moderato-dev/i18n';
import {
  bindCheckbox,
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
import { Button, Checkbox, Form, NumberField, Stack } from '@moderato-dev/ui-contracts/components';
import { useForm } from '@tanstack/react-form';
import type * as Model from '@ticketing/api/reservations';
import { useMemo } from 'react';
import { CorrectTenantsDialog } from './CorrectTenantsDialog.js';
import { platformOrderSettingsSchema, seatsMax } from './platformOrderSettingsSchema.js';
import { usePlatformOrderSettings } from './usePlatformOrderSettings.js';

interface Props {
  settings: Model.PlatformOrderSettingsResponse;
}

export function PlatformOrderSettingsForm({ settings }: Props) {
  const { t } = useTranslation('backoffice');
  const setting = useSettingField();
  const { maxSeatsPerOrderOrigin: origin, ...saved } = settings;
  const isOwnDefault = origin.setIn === 'Platform';
  const schema = useMemo(() => platformOrderSettingsSchema(t), [t]);
  const form = useForm({
    defaultValues: { ...saved, maxSeatsPerOrder: saved.maxSeatsPerOrder },
    ...schemaValidation(schema),
    onSubmit: ({ value }) => {
      const change = schema.parse(value);
      const followsApp = !isOwnDefault && change.maxSeatsPerOrder === saved.maxSeatsPerOrder;
      save.change(followsApp ? { ...change, maxSeatsPerOrder: null } : change);
    },
  });
  const save = usePlatformOrderSettings(() => {
    form.reset();
  });
  const serverErrors = useFieldErrors(save.error);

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
              {...setting(origin, t('settings.orders.defaultHelp'))}
              label={t('settings.orders.seats')}
              minValue={1}
              maxValue={seatsMax}
              step={1}
              testId="order-settings-seats"
            />
          )}
        </form.Field>
        <form.Field name="highestMaxSeatsPerOrder">
          {(field) => (
            <NumberField
              {...bindField<number | null>(field, serverErrors)}
              label={t('settings.orders.highest')}
              description={t('settings.orders.highestHelp')}
              minValue={1}
              maxValue={seatsMax}
              step={1}
              testId="order-settings-highest"
            />
          )}
        </form.Field>
        <form.Field name="isLocked">
          {(field) => (
            <Checkbox
              {...bindCheckbox(field)}
              label={t('settings.orders.lock')}
              description={t('settings.orders.lockHelp')}
              testId="order-settings-lock"
            />
          )}
        </form.Field>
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
          {isOwnDefault ? (
            <Button
              variant="secondary"
              isDisabled={save.isPending}
              onPress={() => {
                save.change({ ...saved, maxSeatsPerOrder: null });
              }}
              testId="order-settings-default"
            >
              {t('settings.useDefault')}
            </Button>
          ) : null}
        </Stack>
      </Stack>
      <UnsavedChangesGuard form={form} />
      {save.toCorrect ? (
        <CorrectTenantsDialog
          planned={save.toCorrect}
          onChoose={(correction) => {
            save.change({ ...save.toCorrect, correction });
          }}
          onClose={save.cancel}
        />
      ) : null}
    </Form>
  );
}
