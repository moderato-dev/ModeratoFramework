import { useApiMutation } from '@moderato-dev/api';
import { useTranslation } from '@moderato-dev/i18n';
import {
  bindField,
  fieldConstraints,
  FormErrorSummary,
  FormProblem,
  schemaValidation,
  useFieldErrors,
} from '@moderato-dev/shell';
import {
  Button,
  Card,
  DateTimeField,
  Form,
  Select,
  Stack,
  TextField,
} from '@moderato-dev/ui-contracts/components';
import { useForm } from '@tanstack/react-form';
import { useQuery } from '@tanstack/react-query';
import { useNavigate } from '@tanstack/react-router';
import { useMemo } from 'react';
import { catalogQueries, schedulePerformanceMutation } from '@ticketing/api/catalog';
import { allHalls } from '../../queries.js';
import { performanceRoute } from '../../routes.js';
import { schedulePerformanceSchema } from './schedulePerformanceSchema.js';

export function SchedulePerformanceForm() {
  const { t } = useTranslation('backoffice');
  const navigate = useNavigate();
  const { data: halls } = useQuery(allHalls);
  const schedule = useApiMutation(schedulePerformanceMutation(), {
    invalidates: [catalogQueries.all()],
  });
  const serverErrors = useFieldErrors(schedule.error);
  const schema = useMemo(() => schedulePerformanceSchema(t), [t]);
  const form = useForm({
    defaultValues: {
      hallId: null as string | null,
      title: '',
      startsAt: null as string | null,
      endsAt: null as string | null,
    },
    ...schemaValidation(schema),
    onSubmit: ({ value }) => {
      schedule.mutate(schema.parse(value), {
        onSuccess: (created) => {
          void navigate({
            to: performanceRoute.fullPath,
            params: { performanceId: created.performanceId },
          });
        },
      });
    },
  });
  return (
    <Card title={t('performance.form')} headingLevel={2}>
      <Form
        aria-label={t('performance.form')}
        onSubmit={() => void form.handleSubmit()}
        summary={<FormErrorSummary form={form} title={t('performance.form')} />}
      >
        <Stack gap="md">
          <FormProblem error={schedule.error} />
          <form.Field name="hallId">
            {(field) => (
              <Select
                {...bindField<string | null>(field, serverErrors)}
                {...fieldConstraints(schema.shape.hallId)}
                label={t('performance.hall')}
                options={(halls?.items ?? []).map((h) => ({ value: h.hallId, label: h.name }))}
                testId="performance-hall"
              />
            )}
          </form.Field>
          <form.Field name="title">
            {(field) => (
              <TextField
                {...bindField<string>(field, serverErrors)}
                {...fieldConstraints(schema.shape.title)}
                label={t('performance.title')}
                testId="performance-title"
              />
            )}
          </form.Field>
          <form.Field name="startsAt">
            {(field) => (
              <DateTimeField
                {...bindField<string | null>(field, serverErrors)}
                {...fieldConstraints(schema.shape.startsAt)}
                label={t('performance.starts.label')}
                testId="performance-start"
              />
            )}
          </form.Field>
          <form.Field name="endsAt">
            {(field) => (
              <DateTimeField
                {...bindField<string | null>(field, serverErrors)}
                {...fieldConstraints(schema.shape.endsAt)}
                label={t('performance.ends.label')}
                testId="performance-end"
              />
            )}
          </form.Field>
          <Stack direction="row">
            <Button type="submit" isPending={schedule.isPending} testId="schedule-performance">
              {t('performance.submit')}
            </Button>
          </Stack>
        </Stack>
      </Form>
    </Card>
  );
}
