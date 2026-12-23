import { useApiMutation } from '@moderato-dev/api';
import { useTranslation } from '@moderato-dev/i18n';
import {
  bindField,
  errorSummaryOf,
  fieldConstraints,
  FormProblem,
  schemaValidation,
} from '@moderato-dev/shell';
import {
  Button,
  Card,
  DateField,
  ErrorSummary,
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
  const schema = useMemo(() => schedulePerformanceSchema(t), [t]);
  const form = useForm({
    defaultValues: {
      hallId: null as string | null,
      title: '',
      date: null as string | null,
      startTime: '',
      endTime: '',
    },
    ...schemaValidation(schema),
    onSubmit: ({ value }) => {
      const performance = schema.parse(value);
      // Local date and time of the browser's zone, sent as an instant.
      const at = (time: string) => new Date(`${performance.date}T${time}`).toISOString();
      schedule.mutate(
        {
          hallId: performance.hallId,
          title: performance.title,
          startsAt: at(performance.startTime),
          endsAt: at(performance.endTime),
        },
        {
          onSuccess: (created) => {
            void navigate({
              to: performanceRoute.fullPath,
              params: { performanceId: created.performanceId },
            });
          },
        },
      );
    },
  });
  return (
    <Card title={t('performance.form')} headingLevel={2}>
      <Form
        aria-label={t('performance.form')}
        onSubmit={() => void form.handleSubmit()}
        summary={
          <form.Subscribe selector={(s) => s.submissionAttempts}>
            {() => <ErrorSummary title={t('performance.form')} errors={errorSummaryOf(form)} />}
          </form.Subscribe>
        }
      >
        <Stack gap="md">
          <FormProblem error={schedule.error} />
          <form.Field name="hallId">
            {(field) => (
              <Select
                {...bindField<string | null>(field)}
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
                {...bindField<string>(field)}
                {...fieldConstraints(schema.shape.title)}
                label={t('performance.title')}
                testId="performance-title"
              />
            )}
          </form.Field>
          <form.Field name="date">
            {(field) => (
              <DateField
                {...bindField<string | null>(field)}
                {...fieldConstraints(schema.shape.date)}
                label={t('performance.date')}
                testId="performance-date"
              />
            )}
          </form.Field>
          <form.Field name="startTime">
            {(field) => (
              <TextField
                {...bindField<string>(field)}
                {...fieldConstraints(schema.shape.startTime)}
                label={t('performance.startTime')}
                description={t('performance.timeHint')}
                inputMode="numeric"
                testId="performance-start"
              />
            )}
          </form.Field>
          <form.Field name="endTime">
            {(field) => (
              <TextField
                {...bindField<string>(field)}
                {...fieldConstraints(schema.shape.endTime)}
                label={t('performance.endTime')}
                description={t('performance.timeHint')}
                inputMode="numeric"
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
