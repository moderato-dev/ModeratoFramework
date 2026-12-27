import { useApiMutation } from '@moderato-dev/api';
import { useTranslation } from '@moderato-dev/i18n';
import { SettingField, SettingsForm } from '@moderato-dev/shell';
import { NumberField } from '@moderato-dev/ui-contracts/components';
import type * as Model from '@ticketing/api/reservations';
import { changeOrderSettingsMutation, reservationsQueries } from '@ticketing/api/reservations';
import { useMemo } from 'react';
import { orderSettingsSchema } from './orderSettingsSchema.js';

export function OrderSettingsForm({ settings }: { settings: Model.OrderSettingsResponse }) {
  const { t } = useTranslation('backoffice');
  const highest = settings.highestMaxSeatsPerOrder;
  const schema = useMemo(() => orderSettingsSchema(t, highest), [t, highest]);
  const save = useApiMutation(changeOrderSettingsMutation(), {
    invalidates: [reservationsQueries.all()],
  });

  return (
    <SettingsForm
      title={t('settings.orders')}
      schema={schema}
      values={{ maxSeatsPerOrder: settings.maxSeatsPerOrder }}
      origins={{ maxSeatsPerOrder: settings.maxSeatsPerOrderOrigin }}
      save={save}
      testId="order-settings"
    >
      {(form) => (
        <SettingField
          of={form}
          as={NumberField}
          name="maxSeatsPerOrder"
          label={t('settings.orders.seats')}
          help={t('settings.orders.seatsHelp', { max: highest })}
          minValue={1}
          maxValue={highest}
          step={1}
          testId="order-settings-seats"
        />
      )}
    </SettingsForm>
  );
}
