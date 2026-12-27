import { useApiMutation } from '@moderato-dev/api';
import { useTranslation } from '@moderato-dev/i18n';
import {
  canSave,
  FormField,
  SchemaForm,
  UnsavedChangesGuard,
  useSchemaForm,
} from '@moderato-dev/shell';
import { Button, TextField } from '@moderato-dev/ui-contracts/components';
import { useQueryClient } from '@tanstack/react-query';
import { renameVenueMutation } from '@ticketing/api/catalog';
import { useMemo } from 'react';
import { venueSchema } from './venueSchema.js';

export interface CurrentVenue {
  id: string;
  slug: string;
  name: string;
}

/** The name of the venue; the address (slug) stays as it is. */
export function VenueForm({ venue }: { venue: CurrentVenue }) {
  const { t } = useTranslation('backoffice');
  const queryClient = useQueryClient();
  const save = useApiMutation(renameVenueMutation(venue.id));
  const schema = useMemo(() => venueSchema(t), [t]);
  const form = useSchemaForm({
    schema,
    defaultValues: { name: venue.name },
    error: save.error,
    onSubmit: ({ name }) => {
      save.mutate(
        { slug: venue.slug, name },
        {
          onSuccess: () => {
            // The header shows the new name; the saved name is the new original value.
            void queryClient.invalidateQueries({ queryKey: ['moderato', 'units'] });
            form.api.reset({ name });
          },
        },
      );
    },
  });

  return (
    <SchemaForm of={form} title={t('venue.title')} problemsTitle={t('venue.title')} testId="venue">
      <FormField
        of={form}
        as={TextField}
        name="name"
        label={t('venue.name')}
        autoComplete="off"
        testId="venue-name"
      />
      <form.api.Subscribe selector={(state) => state}>
        {() => (
          <Button
            type="submit"
            isDisabled={!canSave(form.api)}
            isPending={save.isPending}
            testId="venue-save"
          >
            {t('settings.save')}
          </Button>
        )}
      </form.api.Subscribe>

      <UnsavedChangesGuard form={form.api} />
    </SchemaForm>
  );
}
