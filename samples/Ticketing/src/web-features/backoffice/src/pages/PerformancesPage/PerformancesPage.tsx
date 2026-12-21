import { useApiMutation } from '@moderato-dev/api';
import { useTranslation, type Translation } from '@moderato-dev/i18n';
import {
  bindField,
  errorSummaryOf,
  fieldConstraints,
  FormProblem,
  schemaValidation,
  useListSearch,
} from '@moderato-dev/shell';
import {
  Badge,
  Button,
  Card,
  DateField,
  EmptyState,
  ErrorSummary,
  Form,
  Link,
  PageHeader,
  Pagination,
  Select,
  Stack,
  Table,
  TextField,
  type TableColumn,
} from '@moderato-dev/ui-contracts';
import { useForm } from '@tanstack/react-form';
import { keepPreviousData, useQuery } from '@tanstack/react-query';
import { useNavigate } from '@tanstack/react-router';
import { useMemo } from 'react';
import { z } from 'zod/mini';
import { catalogQueries, schedulePerformanceMutation } from '@ticketing/api/catalog';
import type * as Model from '@ticketing/api/model';
import { allHalls, findPerformances } from '../../queries.js';
import { performanceStateTone } from '../../lib/performanceStateTone.js';
import { performanceRoute, performancesRoute as route } from '../../routes.js';

type Item = Model.PerformanceListItem;
const titleMaxLength = 128;
const timeLength = 5; // hh:mm
const timePattern = /^([01]\d|2[0-3]):[0-5]\d$/;

const schedulePerformanceSchema = (t: Translation<'backoffice'>['t']) => {
  const time = z
    .string()
    .check(
      z.trim(),
      z.minLength(1, t('performance.timeRequired')),
      z.maxLength(timeLength, t('performance.timeInvalid')),
      z.regex(timePattern, t('performance.timeInvalid')),
    );
  return z
    .object({
      hallId: z
        .string(t('performance.hallRequired'))
        .check(z.minLength(1, t('performance.hallRequired'))),
      title: z
        .string()
        .check(
          z.trim(),
          z.minLength(1, t('performance.titleRequired')),
          z.maxLength(titleMaxLength, t('form.tooLong', { max: titleMaxLength })),
        ),
      date: z
        .string(t('performance.dateRequired'))
        .check(z.minLength(1, t('performance.dateRequired'))),
      startTime: time,
      endTime: time,
    })
    .check(
      z.refine((p) => p.endTime > p.startTime, {
        error: t('performance.endBeforeStart'),
        path: ['endTime'],
      }),
    );
};

export function PerformancesPage() {
  const { t } = useTranslation('backoffice');
  const list = useListSearch(route);
  const { data, isPending } = useQuery({
    ...findPerformances(list.query),
    placeholderData: keepPreviousData,
  });
  const pages = list.pagination(data);
  const columns: TableColumn<Item>[] = [
    {
      id: 'title',
      header: t('performances.column.title'),
      isRowHeader: true,
      cell: (p) => <Link to={`/backoffice/performances/${p.performanceId}`}>{p.title}</Link>,
    },
    {
      id: 'starts',
      header: t('performances.column.starts'),
      cell: (p) => t('performance.starts', { when: new Date(p.startsAt) }),
    },
    {
      id: 'state',
      header: t('performances.column.state'),
      cell: (p) => <Badge tone={performanceStateTone[p.state]}>{t(`state.${p.state}`)}</Badge>,
    },
  ];
  return (
    <Stack gap="lg">
      <PageHeader title={t('performances.title')} description={t('performances.description')} />
      <Table
        {...list.table}
        caption={t('performances.title')}
        columns={columns}
        rows={data?.items ?? []}
        getRowId={(p) => p.performanceId}
        isLoading={isPending}
        emptyState={<EmptyState title={t('performances.empty')} />}
      />
      {pages ? <Pagination {...pages} /> : null}
      <SchedulePerformance />
    </Stack>
  );
}

function SchedulePerformance() {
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
                pattern="([01]\d|2[0-3]):[0-5]\d"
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
                pattern="([01]\d|2[0-3]):[0-5]\d"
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
