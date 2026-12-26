import { useTranslation } from '@moderato-dev/i18n';
import { bindField, fieldConstraints, type ServerFieldErrors } from '@moderato-dev/shell';
import {
  Button,
  Heading,
  NumberField,
  Stack,
  TextField,
} from '@moderato-dev/ui-contracts/components';
import { useMemo } from 'react';
import { rowsMax, seatsPerRowMax, zoneSchema } from './createHallSchema.js';
import type { CreateHallFormApi } from './useCreateHallForm.js';

interface Props {
  form: CreateHallFormApi;
  index: number;
  serverErrors: ServerFieldErrors;
  onRemove?: (() => void) | undefined;
}

export function ZoneFields({ form, index, serverErrors, onRemove }: Props) {
  const { t } = useTranslation('backoffice');
  const { shape } = useMemo(() => zoneSchema(t), [t]);
  const number = index + 1;
  return (
    <Stack gap="md">
      <Stack direction="row" align="center" justify="between">
        <Heading level={3}>{t('hall.zone.title', { number })}</Heading>
        {onRemove ? (
          <Button
            size="sm"
            aria-label={t('hall.zone.remove', { number })}
            onPress={onRemove}
            testId={`hall-zone-remove-${String(index)}`}
          >
            {t('hall.zone.removeShort')}
          </Button>
        ) : null}
      </Stack>
      <form.Field name={`zones[${index}].name`}>
        {(field) => (
          <TextField
            {...bindField<string>(field, serverErrors)}
            {...fieldConstraints(shape.name)}
            label={t('hall.zone')}
            testId={`hall-zone-${String(index)}`}
          />
        )}
      </form.Field>
      <form.Field name={`zones[${index}].rows`}>
        {(field) => (
          <NumberField
            {...bindField<number | null>(field, serverErrors)}
            {...fieldConstraints(shape.rows)}
            label={t('hall.rows')}
            minValue={1}
            maxValue={rowsMax}
            step={1}
            testId={`hall-rows-${String(index)}`}
          />
        )}
      </form.Field>
      <form.Field name={`zones[${index}].seatsPerRow`}>
        {(field) => (
          <NumberField
            {...bindField<number | null>(field, serverErrors)}
            {...fieldConstraints(shape.seatsPerRow)}
            label={t('hall.seatsPerRow')}
            minValue={1}
            maxValue={seatsPerRowMax}
            step={1}
            testId={`hall-seats-${String(index)}`}
          />
        )}
      </form.Field>
    </Stack>
  );
}
