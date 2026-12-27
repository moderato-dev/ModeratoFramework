import { useApiMutation } from '@moderato-dev/api';
import { useTranslation } from '@moderato-dev/i18n';
import { useSchemaForm, type SchemaFormApi } from '@moderato-dev/shell';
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
  const form = useSchemaForm({
    schema,
    defaultValues: { name: '', zones: [emptyZone] },
    error: create.error,
    onSubmit: ({ name, zones }) => {
      create.mutate(
        { name, zones: zonesOf(zones) },
        {
          onSuccess: () => {
            form.api.reset();
          },
        },
      );
    },
  });
  return { form, create };
}

export type CreateHallFormApi = SchemaFormApi<{ name: string; zones: (typeof emptyZone)[] }>;
