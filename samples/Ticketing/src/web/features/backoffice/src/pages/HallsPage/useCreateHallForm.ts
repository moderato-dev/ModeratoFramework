import { useApiMutation } from '@moderato-dev/api';
import { useTranslation } from '@moderato-dev/i18n';
import { schemaValidation } from '@moderato-dev/shell';
import { useForm } from '@tanstack/react-form';
import { useMemo } from 'react';
import { catalogQueries, createHallMutation } from '@ticketing/api/catalog';
import { createHallSchema } from './createHallSchema.js';
import { zonesOf } from './zonesOf.js';

export const emptyZone = {
  name: '',
  rows: null as number | null,
  seatsPerRow: null as number | null,
};

export function useCreateHallForm() {
  const { t } = useTranslation('backoffice');
  const create = useApiMutation(createHallMutation(), { invalidates: [catalogQueries.all()] });
  const schema = useMemo(() => createHallSchema(t), [t]);
  const form = useForm({
    defaultValues: { name: '', zones: [emptyZone] },
    ...schemaValidation(schema),
    onSubmit: ({ value, formApi }) => {
      const hall = schema.parse(value);
      create.mutate(
        { name: hall.name, zones: zonesOf(hall.zones) },
        {
          onSuccess: () => {
            formApi.reset();
          },
        },
      );
    },
  });
  return { form, schema, create };
}

export type CreateHallFormApi = ReturnType<typeof useCreateHallForm>['form'];
