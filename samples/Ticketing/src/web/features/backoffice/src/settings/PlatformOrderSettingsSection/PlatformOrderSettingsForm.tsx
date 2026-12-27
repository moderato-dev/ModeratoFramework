import { useTranslation } from '@moderato-dev/i18n';
import { FormField, SettingField, SettingsForm } from '@moderato-dev/shell';
import { Checkbox, NumberField } from '@moderato-dev/ui-contracts/components';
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
  const { maxSeatsPerOrderOrigin: origin, ...saved } = settings;
  const schema = useMemo(() => platformOrderSettingsSchema(t), [t]);
  const save = usePlatformOrderSettings();

  return (
    <SettingsForm
      title={t('settings.orders')}
      schema={schema}
      values={saved}
      origins={{ maxSeatsPerOrder: origin }}
      save={save}
      toChange={(change): Model.ChangePlatformOrderSettingsRequest => {
        const followsApp =
          origin.setIn !== 'Platform' && change.maxSeatsPerOrder === saved.maxSeatsPerOrder;
        return followsApp ? { ...change, maxSeatsPerOrder: null } : change;
      }}
      level="Platform"
      testId="order-settings"
    >
      {(form) => (
        <>
          <SettingField
            of={form}
            as={NumberField}
            name="maxSeatsPerOrder"
            label={t('settings.orders.seats')}
            help={t('settings.orders.defaultHelp')}
            minValue={1}
            maxValue={seatsMax}
            step={1}
            testId="order-settings-seats"
          />
          <FormField
            of={form}
            as={NumberField}
            name="highestMaxSeatsPerOrder"
            label={t('settings.orders.highest')}
            description={t('settings.orders.highestHelp')}
            minValue={1}
            maxValue={seatsMax}
            step={1}
            testId="order-settings-highest"
          />
          <FormField
            of={form}
            as={Checkbox}
            name="isLocked"
            label={t('settings.orders.lock')}
            description={t('settings.orders.lockHelp')}
            testId="order-settings-lock"
          />
          {save.toCorrect ? (
            <CorrectTenantsDialog
              planned={save.toCorrect}
              onChoose={(correction) => {
                save.correct(correction, () => {
                  form.api.reset();
                });
              }}
              onClose={save.cancel}
            />
          ) : null}
        </>
      )}
    </SettingsForm>
  );
}
