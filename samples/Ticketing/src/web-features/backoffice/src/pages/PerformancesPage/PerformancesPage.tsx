import { isBusinessProblem, problemText, useApiMutation } from '@moderato-dev/api';
import { useTranslation } from '@moderato-dev/i18n';
import {
  applyServerErrors,
  bindField,
  errorSummaryOf,
  rules,
  useRouteSearch,
} from '@moderato-dev/shell';
import {
  Alert,
  Badge,
  Button,
  Card,
  DateField,
  EmptyState,
  ErrorSummary,
  Form,
  Link,
  PageHeader,
  Select,
  Stack,
  Table,
  TextField,
  type TableColumn,
} from '@moderato-dev/ui-contracts';
import { useForm } from '@tanstack/react-form';
import { keepPreviousData, useQuery } from '@tanstack/react-query';
import { useNavigate } from '@tanstack/react-router';
import { useState } from 'react';
import { catalogQueries, schedulePerformanceMutation } from '@ticketing/api/catalog';
import type * as Model from '@ticketing/api/model';
import { allHalls, findPerformances } from '../../queries.js';
import { performanceStateTone } from '../../lib/performanceStateTone.js';
import { Pager } from '../../components/Pager.js';
import { performanceRoute, performancesRoute as route } from '../../routes.js';

type Item = Model.PerformanceListItem;
const timePattern = /^([01]\d|2[0-3]):[0-5]\d$/;

export function PerformancesPage() {
  const { t } = useTranslation('backoffice');
  const { page } = useRouteSearch(route);
  const { data, isPending } = useQuery({
    ...findPerformances(page),
    placeholderData: keepPreviousData,
  });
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
        caption={t('performances.title')}
        columns={columns}
        rows={data?.items ?? []}
        getRowId={(p) => p.performanceId}
        isLoading={isPending}
        emptyState={<EmptyState title={t('performances.empty')} />}
      />
      <Pager data={data} to={route.fullPath} />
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
  const [failure, setFailure] = useState<string | undefined>();
  const form = useForm({
    defaultValues: {
      hallId: null as string | null,
      title: '',
      date: null as string | null,
      startTime: '',
      endTime: '',
    },
    onSubmit: async ({ value, formApi }) => {
      setFailure(undefined);
      // Local date and time of the browser's zone, sent as an instant.
      const at = (time: string) => new Date(`${value.date ?? ''}T${time}`).toISOString();
      try {
        const created = await schedule.mutateAsync({
          hallId: value.hallId ?? '',
          title: value.title.trim(),
          startsAt: at(value.startTime),
          endsAt: at(value.endTime),
        });
        await navigate({
          to: performanceRoute.fullPath,
          params: { performanceId: created.performanceId },
        });
      } catch (error) {
        const unmatched = applyServerErrors(formApi, error);
        if (unmatched.length > 0 || isBusinessProblem(error)) {
          setFailure(problemText(error, t('performance.failed')));
        }
      }
    },
  });
  const timeRule = ({ value }: { value: string }) =>
    rules.required(t('performance.timeRequired'))({ value }) ??
    rules.pattern(timePattern, t('performance.timeInvalid'))({ value });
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
          {failure ? (
            <Alert tone="danger" live="assertive">
              {failure}
            </Alert>
          ) : null}
          <form.Field
            name="hallId"
            validators={{ onSubmit: rules.required(t('performance.hallRequired')) }}
          >
            {(field) => (
              <Select
                {...bindField<string | null>(field)}
                label={t('performance.hall')}
                isRequired
                options={(halls?.items ?? []).map((h) => ({ value: h.hallId, label: h.name }))}
                testId="performance-hall"
              />
            )}
          </form.Field>
          <form.Field
            name="title"
            validators={{
              onSubmit: rules.required(t('performance.titleRequired')),
              onBlur: rules.required(t('performance.titleRequired')),
            }}
          >
            {(field) => (
              <TextField
                {...bindField<string>(field)}
                label={t('performance.title')}
                isRequired
                maxLength={128}
                testId="performance-title"
              />
            )}
          </form.Field>
          <form.Field
            name="date"
            validators={{ onSubmit: rules.required(t('performance.dateRequired')) }}
          >
            {(field) => (
              <DateField
                {...bindField<string | null>(field)}
                label={t('performance.date')}
                isRequired
                testId="performance-date"
              />
            )}
          </form.Field>
          <form.Field name="startTime" validators={{ onSubmit: timeRule }}>
            {(field) => (
              <TextField
                {...bindField<string>(field)}
                label={t('performance.startTime')}
                description={t('performance.timeHint')}
                isRequired
                maxLength={5}
                pattern="([01]\d|2[0-3]):[0-5]\d"
                inputMode="numeric"
                testId="performance-start"
              />
            )}
          </form.Field>
          <form.Field
            name="endTime"
            validators={{
              onSubmit: ({ value, fieldApi }) => {
                const invalid = timeRule({ value });
                if (invalid) {
                  return invalid;
                }
                return value <= fieldApi.form.getFieldValue('startTime')
                  ? t('performance.endBeforeStart')
                  : undefined;
              },
            }}
          >
            {(field) => (
              <TextField
                {...bindField<string>(field)}
                label={t('performance.endTime')}
                description={t('performance.timeHint')}
                isRequired
                maxLength={5}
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
