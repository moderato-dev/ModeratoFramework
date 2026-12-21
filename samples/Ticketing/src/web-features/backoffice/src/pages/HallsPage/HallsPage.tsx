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
  Button,
  Card,
  EmptyState,
  ErrorSummary,
  Form,
  NumberField,
  PageHeader,
  Stack,
  Table,
  TextField,
  type TableColumn,
} from '@moderato-dev/ui-contracts';
import { useForm } from '@tanstack/react-form';
import { keepPreviousData, useQuery } from '@tanstack/react-query';
import { useState } from 'react';
import { catalogQueries, createHallMutation } from '@ticketing/api/catalog';
import type * as Model from '@ticketing/api/model';
import { listHalls } from '../../queries.js';
import { Pager } from '../../components/Pager.js';
import { hallsRoute as route } from '../../routes.js';

type Hall = Model.HallListItem;

// One zone of `rows` rows (A, B, …) with `seatsPerRow` seats each (A1, A2, …): seat labels are unique within the hall.
const zoneOf = (name: string, rows: number, seatsPerRow: number): Model.ZoneLayout => ({
  name,
  rows: Array.from({ length: rows }, (_, r) => {
    const label = String.fromCharCode(65 + r);
    return {
      label,
      seats: Array.from({ length: seatsPerRow }, (_s, s) => `${label}${String(s + 1)}`),
    };
  }),
});

export function HallsPage() {
  const { t } = useTranslation('backoffice');
  const { page } = useRouteSearch(route);
  const { data, isPending } = useQuery({ ...listHalls(page), placeholderData: keepPreviousData });
  const columns: TableColumn<Hall>[] = [
    { id: 'name', header: t('halls.column.name'), isRowHeader: true, cell: (h) => h.name },
    {
      id: 'capacity',
      header: t('halls.column.capacity'),
      align: 'end',
      cell: (h) => String(h.capacity),
    },
  ];
  return (
    <Stack gap="lg">
      <PageHeader title={t('halls.title')} description={t('halls.description')} />
      <Table
        caption={t('halls.title')}
        columns={columns}
        rows={data?.items ?? []}
        getRowId={(h) => h.hallId}
        isLoading={isPending}
        emptyState={<EmptyState title={t('halls.empty')} />}
      />
      <Pager data={data} to={route.fullPath} />
      <CreateHall />
    </Stack>
  );
}

function CreateHall() {
  const { t } = useTranslation('backoffice');
  const create = useApiMutation(createHallMutation(), { invalidates: [catalogQueries.all()] });
  const [failure, setFailure] = useState<string | undefined>();
  const form = useForm({
    defaultValues: {
      name: '',
      zone: '',
      rows: null as number | null,
      seatsPerRow: null as number | null,
    },
    onSubmit: async ({ value, formApi }) => {
      setFailure(undefined);
      try {
        await create.mutateAsync({
          name: value.name.trim(),
          zones: [zoneOf(value.zone.trim(), value.rows ?? 0, value.seatsPerRow ?? 0)],
        });
        formApi.reset();
      } catch (error) {
        const unmatched = applyServerErrors(formApi, error);
        if (unmatched.length > 0 || isBusinessProblem(error)) {
          setFailure(problemText(error, t('halls.failed')));
        }
      }
    },
  });
  return (
    <Card title={t('hall.form')} headingLevel={2}>
      <Form
        aria-label={t('hall.form')}
        onSubmit={() => void form.handleSubmit()}
        summary={
          <form.Subscribe selector={(s) => s.submissionAttempts}>
            {() => <ErrorSummary title={t('hall.form')} errors={errorSummaryOf(form)} />}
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
            name="name"
            validators={{
              onSubmit: rules.required(t('hall.nameRequired')),
              onBlur: rules.required(t('hall.nameRequired')),
            }}
          >
            {(field) => (
              <TextField
                {...bindField<string>(field)}
                label={t('hall.name')}
                isRequired
                maxLength={128}
                testId="hall-name"
              />
            )}
          </form.Field>
          <form.Field name="zone" validators={{ onSubmit: rules.required(t('hall.zoneRequired')) }}>
            {(field) => (
              <TextField
                {...bindField<string>(field)}
                label={t('hall.zone')}
                isRequired
                maxLength={100}
                testId="hall-zone"
              />
            )}
          </form.Field>
          <form.Field
            name="rows"
            validators={{
              onSubmit: ({ value }) =>
                value === null || value < 1 || value > 26 ? t('hall.rowsRequired') : undefined,
            }}
          >
            {(field) => (
              <NumberField
                {...bindField<number | null>(field)}
                label={t('hall.rows')}
                isRequired
                minValue={1}
                maxValue={26}
                step={1}
                testId="hall-rows"
              />
            )}
          </form.Field>
          <form.Field
            name="seatsPerRow"
            validators={{
              onSubmit: ({ value, fieldApi }) => {
                if (value === null || value < 1 || value > 50) {
                  return t('hall.seatsRequired');
                }
                return (fieldApi.form.getFieldValue('rows') ?? 0) * value > 500
                  ? t('hall.tooBig')
                  : undefined;
              },
            }}
          >
            {(field) => (
              <NumberField
                {...bindField<number | null>(field)}
                label={t('hall.seatsPerRow')}
                isRequired
                minValue={1}
                maxValue={50}
                step={1}
                testId="hall-seats"
              />
            )}
          </form.Field>
          <Stack direction="row">
            <Button type="submit" isPending={create.isPending} testId="create-hall">
              {t('hall.submit')}
            </Button>
          </Stack>
        </Stack>
      </Form>
    </Card>
  );
}
