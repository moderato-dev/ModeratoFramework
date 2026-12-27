import { useApiMutation } from '@moderato-dev/api';
import { useTranslation } from '@moderato-dev/i18n';
import { FormField, SchemaForm, useSchemaForm } from '@moderato-dev/shell';
import {
  Button,
  Card,
  DateTimeField,
  Select,
  Stack,
  TextField,
} from '@moderato-dev/ui-contracts/components';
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
  const form = useSchemaForm({
    schema,
    defaultValues: {
      hallId: null as string | null,
      title: '',
      startsAt: null as string | null,
      endsAt: null as string | null,
    },
    error: schedule.error,
    onSubmit: (performance) => {
      schedule.mutate(performance, {
        onSuccess: ({ performanceId }) => {
          void navigate({ to: performanceRoute.fullPath, params: { performanceId } });
        },
      });
    },
  });
  return (
    <Card title={t('performance.form')} headingLevel={2}>
      <SchemaForm of={form} title={t('performance.form')} problemsTitle={t('performance.form')}>
        <FormField
          of={form}
          as={Select}
          name="hallId"
          label={t('performance.hall')}
          options={(halls?.items ?? []).map((h) => ({ value: h.hallId, label: h.name }))}
          testId="performance-hall"
        />
        <FormField
          of={form}
          as={TextField}
          name="title"
          label={t('performance.title')}
          testId="performance-title"
        />
        <FormField
          of={form}
          as={DateTimeField}
          name="startsAt"
          label={t('performance.starts.label')}
          testId="performance-start"
        />
        <FormField
          of={form}
          as={DateTimeField}
          name="endsAt"
          label={t('performance.ends.label')}
          testId="performance-end"
        />
        <Stack direction="row">
          <Button type="submit" isPending={schedule.isPending} testId="schedule-performance">
            {t('performance.submit')}
          </Button>
        </Stack>
      </SchemaForm>
    </Card>
  );
}
