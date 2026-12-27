import { useTranslation } from '@moderato-dev/i18n';
import { FormField } from '@moderato-dev/shell';
import {
  Button,
  Heading,
  NumberField,
  Stack,
  TextField,
} from '@moderato-dev/ui-contracts/components';
import { rowsMax, seatsPerRowMax } from './createHallSchema.js';
import type { CreateHallFormApi } from './useCreateHallForm.js';

interface Props {
  form: CreateHallFormApi;
  index: number;
  onRemove?: (() => void) | undefined;
}

export function ZoneFields({ form, index, onRemove }: Props) {
  const { t } = useTranslation('backoffice');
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
      <FormField
        of={form}
        as={TextField}
        name={`zones[${index}].name`}
        label={t('hall.zone')}
        testId={`hall-zone-${String(index)}`}
      />
      <FormField
        of={form}
        as={NumberField}
        name={`zones[${index}].rows`}
        label={t('hall.rows')}
        minValue={1}
        maxValue={rowsMax}
        step={1}
        testId={`hall-rows-${String(index)}`}
      />
      <FormField
        of={form}
        as={NumberField}
        name={`zones[${index}].seatsPerRow`}
        label={t('hall.seatsPerRow')}
        minValue={1}
        maxValue={seatsPerRowMax}
        step={1}
        testId={`hall-seats-${String(index)}`}
      />
    </Stack>
  );
}
