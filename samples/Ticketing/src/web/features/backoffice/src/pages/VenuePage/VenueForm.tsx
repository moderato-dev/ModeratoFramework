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
  useFieldErrors,
} from '@moderato-dev/shell';
import { Button, Form, Stack, TextField } from '@moderato-dev/ui-contracts/components';
import { useForm } from '@tanstack/react-form';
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
  const serverErrors = useFieldErrors(save.error);
  const schema = useMemo(() => venueSchema(t), [t]);
  const form = useForm({
    defaultValues: { name: venue.name },
    ...schemaValidation(schema),
    onSubmit: ({ value }) => {
      save.mutate(
        { slug: venue.slug, name: schema.parse(value).name },
        {
          onSuccess: () => {
            // The header shows the new name; the saved name is the new original value.
            void queryClient.invalidateQueries({ queryKey: ['moderato', 'units'] });
            form.reset({ name: schema.parse(value).name });
          },
        },
      );
    },
  });

  return (
    <Form
      aria-label={t('venue.title')}
      onSubmit={() => void form.handleSubmit()}
      summary={
        <>
          <FormProblem error={save.error} testId="venue-problem" />
          <FormErrorSummary form={form} title={t('venue.title')} />
        </>
      }
    >
      <Stack gap="md">
        <form.Field name="name">
          {(field) => (
            <TextField
              {...bindField<string>(field, serverErrors)}
              {...fieldConstraints(schema.shape.name)}
              label={t('venue.name')}
              autoComplete="off"
              testId="venue-name"
            />
          )}
        </form.Field>
        <form.Subscribe selector={(state) => state}>
          {() => (
            <Button
              type="submit"
              isDisabled={!canSave(form)}
              isPending={save.isPending}
              testId="venue-save"
            >
              {t('settings.save')}
            </Button>
          )}
        </form.Subscribe>
      </Stack>
      <UnsavedChangesGuard form={form} />
    </Form>
  );
}
